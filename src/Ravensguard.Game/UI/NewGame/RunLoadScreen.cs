using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Ravensguard.Sim.Codex;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Worlds;
using Ravensguard.Game.World;

namespace Ravensguard.Game.UI.NewGame;

/// <summary>
/// Loading a saved run: the world's continent and history (from the cache or regenerated and verified), the save, the region and people rebuilt from it
/// (<see cref="WorldSave.Restore"/>), the Codex of the world with the run's progress, then the street view with the hero standing where the save left it.
/// Everything slow runs on a worker; engine and shared state are read on the main thread first.
/// </summary>
public partial class RunLoadScreen : Control
{
    const int Steps = 4;
    sealed record Inputs(RunEntry Entry, ContentBundle Content, WorldLibrary Library, LoadedWorld? Cached, System.Collections.Generic.List<CodexRule> Rules, NewGameDraft? Legend = null, string Now = "");
    sealed record Loaded(WorldState State, SaveHeader Header, LoadedWorld World, CodexBook Codex, string StartSettlement, WorldRuntime Runtime, string RunName = "", string? SavePath = null, string? SaveError = null, bool Ironman = false);

    readonly ScreenRouter _router;
    readonly RunEntry _entry;
    readonly Label[] _step = new Label[Steps];
    ProgressBar _bar = null!;
    Label _error = null!;
    Task<Loaded>? _task;
    Inputs? _in;
    readonly CancellationTokenSource _cts = new();
    volatile int _at;
    bool _done;
    volatile LoadReport? _ask;                                  // set by the worker when the content changed; the main thread shows it, the worker waits for the answer
    bool _asked;
    readonly TaskCompletionSource<bool> _answer = new();

    readonly NewGameDraft? _legend;     // P8-HR-1: a new character after the legend of the ended run being loaded

    RunLoadScreen(ScreenRouter router, RunEntry entry, NewGameDraft? legend = null) { _router = router; _entry = entry; _legend = legend; }

    /// <summary>Opens the loading screen for a save (it replaces itself with the street view when ready).</summary>
    public static void Open(ScreenRouter router, RunEntry entry) => router.Push(new RunLoadScreen(router, entry));

    /// <summary>
    /// P8-HR-1: loads the ended run <paramref name="entry"/> and puts the new character of <paramref name="draft"/> into it (<see cref="AfterTheLegend.Begin"/>), saves that as a new run of the world (the ended
    /// run's files are never written) and walks in. The ended hero stays in the world as a person.
    /// </summary>
    public static void OpenAfterLegend(ScreenRouter router, RunEntry entry, NewGameDraft draft) => router.Push(new RunLoadScreen(router, entry, draft));

    /// <summary>The save of the ended run <paramref name="run"/> of a world (its newest readable manual or Ironman slot), or null.</summary>
    public static RunEntry? EndedEntry(string worldId, string run) =>
        RunCatalog.List(NewGameServices.Library, worldId).FirstOrDefault(e => e is { Ended: true, Readable: true, Autosave: false } && (RunCatalog.RunOf(e.Slot) is { Length: > 0 } r ? r : e.Slot) == run);

    public override void _ExitTree() => _cts.Cancel();

    public override void _Ready()
    {
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(480, 0) };
        v.AddThemeConstantOverride("separation", 10);
        center.AddChild(v);
        v.AddChild(new LogoView(L.T("MENU_TITLE")));                  // P8-PP-1g: the wordmark on the loading screen
        v.AddChild(UiKit.Title(L.T("LOAD_TITLE")));
        v.AddChild(new Label { Text = RunCatalog.Title(_entry), ThemeTypeVariation = "GoldLabel" });
        for (int i = 0; i < Steps; i++) { _step[i] = new Label(); v.AddChild(_step[i]); }
        _bar = new ProgressBar { MaxValue = Steps, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 18) };
        v.AddChild(_bar);
        _error = new Label { ThemeTypeVariation = "WarnLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        v.AddChild(_error);
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 220);
        back.Pressed += _router.Pop;
        v.AddChild(back);

        try
        {
            var content = NewGameServices.Content();
            if (_legend != null && NewGameServices.CheckLibraryWritable(NewGameServices.Library) is { } bad) throw new InvalidOperationException(bad);
            _in = new Inputs(_entry, content, NewGameServices.Library, NewGameServices.Cached(_entry.WorldId), CodexRules.FromInput(), _legend, NewGameServices.NowText());
        }
        catch (Exception e) { _done = true; _error.Text = L.F("LOAD_FAILED", e.Message); Refresh(); return; }
        var inputs = _in; var ct = _cts.Token;
        _task = Task.Run(() => Load(inputs, ct), ct);
        Refresh();
    }

    Loaded Load(Inputs bi, CancellationToken ct)
    {
        _at = 0;
        var lib = bi.Library; var content = bi.Content;
        var world = bi.Cached ?? lib.Load(bi.Entry.WorldId, content.Hash, null, ct);
        ct.ThrowIfCancellationRequested();
        _at = 1;
        var file = new SaveReader().Load(bi.Entry.Path);
        ct.ThrowIfCancellationRequested();
        // the pre-load report (plan 2.11): refused with its cause, or shown for Continue / Cancel before anything is loaded
        // a save from before the game recorded its mods holds none: nothing to compare then, so it is not reported as every mod added
        var mods = file.Header.Mods.Count == 0 ? null : content.Installed;
        var report = WorldSave.Inspect(file, content.Db, content.Hash, mods, world.Continent, world.History);
        if (!report.CanLoad) throw new SaveException(report.ToText());
        foreach (var notice in report.Notices) GD.PushWarning(notice);   // P7-CN1: informational, never asks (coinage 2.3)
        if (report.NeedsConfirmation)
        {
            _ask = report;
            if (!_answer.Task.WaitAsync(ct).GetAwaiter().GetResult()) throw new OperationCanceledException(ct);
        }
        ct.ThrowIfCancellationRequested();
        _at = 2;
        var state = WorldSave.Restore(file, content.Db, content.Hash, mods, world.Continent, world.History);
        state.Content = content.Db; // the next save diffs the people against the regenerated ones (note N24)
        foreach (var note in state.LoadNotes) GD.PushWarning(note);   // content ids mapped by name, goods written off (ContentRemap)
        // P8-HR-1: a new character after the legend joins the ended world before its runtime is made (the wiring reads the hero's id when it is attached)
        Ravensguard.Content.OriginDef? legendOrigin = null;
        if (bi.Legend is { } d)
        {
            if (!content.Db.TryGet<Ravensguard.Content.OriginDef>(d.OriginId, out legendOrigin)) throw new SaveException("unknown origin " + d.OriginId);
            var newHero = Ravensguard.Sim.Characters.HeroRecord.FromOrigin(d.Name, d.Female, legendOrigin);
            if (Ravensguard.Sim.Endings.AfterTheLegend.Begin(state, content.Db, newHero, state.Clock.Now.Seconds) == null) throw new SaveException(L.T("hr_not_ended"));
        }
        ct.ThrowIfCancellationRequested();
        _at = 3;
        // the abstract world of the run: the home region's records from their sections, the other regions' sections waiting in a folder until the hero comes near
        var runtime = new WorldRuntime(state, content.Db, StreetSource.MakePager());
        try
        {
            if (ct.IsCancellationRequested) ct.ThrowIfCancellationRequested();
            var region = state.Population.Region;
            var codex = CodexBook.Build(world.History, region, bi.Rules);
            if (state.Live == null && state.Codex != null) codex.Apply(state.Codex); // a save made before the live section existed (the build's first save)
            string start = "";
            if (state.Live == null)
            {
                var origin = legendOrigin ?? (lib.ReadRunInfo(bi.Entry.WorldId, RunCatalog.RunOf(bi.Entry.Slot) is { Length: > 0 } runOf ? runOf : bi.Entry.Slot) is { } info && content.Db.TryGet<Ravensguard.Content.OriginDef>(info.OriginId, out var o) ? o : null);
                start = RegionBuildScreen.ChooseStart(region, origin);
            }
            if (bi.Legend is not { } nd) return new Loaded(state, file.Header, world, codex, start, runtime);
            // the new run's first save and run file (a new run of the world: the ended run's own files stay as they are)
            string runName = WorldLibrary.Slug(nd.Name) + "-" + (lib.ListRuns(bi.Entry.WorldId).Count + 1);
            string? path = null, saveError = null;
            try
            {
                var capture = WorldSave.Capture(state, content.Hash, Ravensguard.Game.Diagnostics.GameDiagnostics.BuildVersion, NewGameServices.InstalledMods(), nd.Ironman);
                var writer = new SaveWriter(lib.RunsDirectory(bi.Entry.WorldId), runName);
                path = (nd.Ironman ? writer.WriteIronmanAsync(capture) : writer.WriteManualAsync(capture, runName)).GetAwaiter().GetResult();
                lib.WriteRunInfo(bi.Entry.WorldId, runName, new WorldLibrary.RunInfo(nd.Name, nd.Female, nd.OriginId, legendOrigin?.Ambition ?? "", nd.Ironman, state.EmbarkCellX, state.EmbarkCellY, bi.Now, state.Difficulty.ToArray()));
            }
            catch (Exception e) { saveError = e.Message; GD.PushWarning("could not write the first save: " + e.Message); }
            return new Loaded(state, file.Header, world, codex, start, runtime, runName, path, saveError, nd.Ironman);
        }
        catch { runtime.Dispose(); throw; } // a failed or cancelled load leaves no worker and no page folder behind
    }

    void Refresh()
    {
        string[] keys = ["LOAD_STEP_WORLD", "LOAD_STEP_SAVE", "LOAD_STEP_REGION", "LOAD_STEP_VIEW"];
        for (int i = 0; i < Steps; i++) _step[i].Text = (i < _at ? "[x] " : i == _at ? "[>] " : "[ ] ") + L.T(keys[i]);
        _bar.Value = _at;
    }

    public override void _Process(double delta)
    {
        if (_task == null || _done) return;
        if (_ask is { } ask && !_asked)
        {
            _asked = true;
            LoadReportDialog.Ask(_router, ask, false, () => _answer.TrySetResult(true), () => { _answer.TrySetResult(false); _done = true; _router.Pop(); });
        }
        Refresh();
        if (!_task.IsCompleted) return;
        _done = true;
        if (_cts.IsCancellationRequested || _task.IsCanceled) return;
        if (_task.IsFaulted)
        {
            var ex = _task.Exception!.GetBaseException();
            _error.Text = L.F("LOAD_FAILED", ex.Message);
            GD.PushWarning("run load failed: " + ex);
            return;
        }
        var r = _task.Result;
        _at = Steps; Refresh();
        NewGameServices.Remember(r.World);
        if (r.State.Ending != null)                                     // P8-EN-1: an ended run is read-only; it opens as its epilogue, over the menu, and its world stays in the library
        {
            r.Runtime.Dispose();
            _router.Pop();
            EpilogueScreen.Open(_router, r.State, _in!.Content.Db, null, _entry.WorldId);
            return;
        }
        var lib = _in!.Library;
        string slot = _entry.Slot;
        bool afterLegend = _in.Legend != null;
        if (afterLegend && r.SaveError != null) _router.ShowModal(L.T("RB_SAVE_FAILED_TITLE"), L.F("RB_SAVE_FAILED", r.SaveError), (L.T("UI_OK"), null));
        string runName = afterLegend ? r.RunName : RunCatalog.ManualNameFor(slot, r.State.Hero?.Name, lib.ListRuns(_entry.WorldId).Count);
        var session = new RunSession(r.State, runName, afterLegend ? r.Ironman : r.Header.Ironman, afterLegend ? r.SavePath : _entry.Path, lib, _in.Content.Hash, _entry.WorldId, r.Runtime);
        var opt = new StreetOptions { Poi = r.State.Live == null ? "at:" + r.StartSettlement : null };
        var view = StreetView.ForRegion(r.State.Population.Region, r.State.Population, _in.Content.Db, _router, opt, r.State.Chunks,
            hero: r.State.Hero, codex: r.Codex, history: r.World.History, continent: r.World.Continent, resume: r.State.Live, regionSettings: r.State.RegionSettings, runtime: r.Runtime);
        view.Run = session;
        _router.Replace(view);
    }
}

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Ravensguard.Content;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;

namespace Ravensguard.Game.UI.NewGame;

/// <summary>Loaded base content plus its hash (the world library records the hash a world was made with).</summary>
public sealed record ContentBundle(ContentDatabase Db, string Hash, string Dir, IReadOnlyList<Ravensguard.Sim.Save.ModEntry>? Mods = null, IReadOnlyList<Ravensguard.Sim.Construction.BlueprintProblem>? Problems = null)
{
    /// <summary>P8-MD-2: the player's blueprint files the loader left out or warned about (file, line, field, cause).</summary>
    public IReadOnlyList<Ravensguard.Sim.Construction.BlueprintProblem> BlueprintProblems => Problems ?? [];
    /// <summary>The mods really loaded (id and version, load order): what saves record and the load report compares (P5-I).</summary>
    public IReadOnlyList<Ravensguard.Sim.Save.ModEntry> Installed => Mods ?? [];
}

/// <summary>What the player has chosen so far in the new-game flow. Plain data; screens read and write it, nothing else does.</summary>
public sealed class NewGameDraft
{
    public string Name = "";
    public bool Female;
    public string OriginId = "";
    public bool Ironman;
    /// <summary>The honest sliders (difficulty-sliders.md); Ironman and the ageing pace are taken from <see cref="Ironman"/> and the world when the run starts.</summary>
    public Ravensguard.Sim.Core.Difficulty Difficulty = Ravensguard.Sim.Core.Difficulty.Default;
    /// <summary>Library world folder id, or null for a new world.</summary>
    public string? LibraryWorldId;
    public string WorldName = "";
    public ContinentSettings Continent = new();
    public HistorySettings History = new();
    /// <summary>The chosen embark window; null means the Quick Start auto pick.</summary>
    public EmbarkScore? Embark;
    public bool ChooseRegion;
    /// <summary>P8-HR-1: the run name of an ended run of the library world to start "after the legend" of (a new character in the ended world), or null for a start from the first day.</summary>
    public string? AfterLegendRun;
}

/// <summary>Content, library and background-job plumbing shared by the new-game screens.</summary>
public static class NewGameServices
{
    static string? _libraryOverride;
    static ContentBundle? _content;
    static LoadedWorld? _cached;

    /// <summary>Dev/test hook: <c>--ng-throttle-ms N</c> sleeps N ms per simulated year so the creation screen can be watched or photographed.</summary>
    public static int ThrottleMsPerYear { get; set; }

    public static void Configure(string[] args)
    {
        int i = Array.IndexOf(args, "--ng-library");
        if (i >= 0 && i + 1 < args.Length) _libraryOverride = args[i + 1];
        Tools.BlueprintEditor.EditorLibrary.ContentReloaded -= OnBlueprintsReloaded;
        Tools.BlueprintEditor.EditorLibrary.ContentReloaded += OnBlueprintsReloaded; // hot reload: the next region is generated from the saved blueprints
        i = Array.IndexOf(args, "--ng-throttle-ms");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var ms)) ThrottleMsPerYear = ms;
    }

    public static WorldLibrary Library => new(_libraryOverride ?? ProjectSettings.GlobalizePath("user://worlds"));

    /// <summary>Null when the library root can be created and written to; otherwise the reason. Checked on the main thread before generation starts, so a long build never ends in a lost world.</summary>
    public static string? CheckLibraryWritable(WorldLibrary? lib = null)
    {
        try
        {
            var root = (lib ?? Library).Root;
            Directory.CreateDirectory(root);
            var probe = Path.Combine(root, ".write-test-" + System.Environment.ProcessId);
            File.WriteAllText(probe, "x");
            File.Delete(probe);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static string NowText() => Time.GetDatetimeStringFromSystem(false, true);

    static void OnBlueprintsReloaded(Ravensguard.Sim.Building.BuildingLibrary _) => InvalidateContent();
    /// <summary>Forgets the loaded content, so the next <see cref="Content"/> call reads base plus the user blueprint mod again (the blueprint editor raises a reload after each save: hot reload).</summary>
    public static void InvalidateContent() => _content = null;

    /// <summary>The mods the game loaded, as the save header records them.</summary>
    public static IReadOnlyList<Ravensguard.Sim.Save.ModEntry> InstalledMods() => Content().Installed;

    /// <summary>The mod folders of <c>user://mods/</c> the game loads: every folder with a <c>mod.json</c> except the two it writes itself (<c>player_blueprints</c>, <c>user_blueprints</c>), in folder-name order.</summary>
    public static List<string> ThirdPartyMods()
    {
        var res = new List<string>();
        try
        {
            string root = Path.GetFullPath(ProjectSettings.GlobalizePath("user://mods"));
            if (!Directory.Exists(root)) return res;
            foreach (var d in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(d);
                if (name is Ravensguard.Sim.Construction.PlayerBlueprintMod.ModId or Tools.BlueprintEditor.EditorLibrary.UserModId) continue;
                if (File.Exists(Path.Combine(d, "mod.json"))) res.Add(d);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { GD.PushWarning("[mods] the mods folder could not be read: " + ex.Message); }
        return res;
    }

    /// <summary>The base content's hash joined with the files of the third-party mods (their manifests read as the loader reads them).</summary>
    static string ModsHash(string baseHash, IReadOnlyList<string> mods)
    {
        var infos = new List<ModInfo>(); var rep = new ContentReport(); int i = 0;
        foreach (var m in mods) { var info = ModLoader.ReadManifest(m, i++, rep); if (info != null) infos.Add(info); }
        var text = baseHash + "|" + ContentHasher.Compute(infos);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    /// <summary>P8-RL-1: a build ships <c>content_cache/</c> next to the game (made by <c>WorldTool content-cache</c>); the first start copies what the user's cache lacks, so it does not validate the content again.</summary>
    static void SeedContentCache(string userCache)
    {
        try
        {
            string seed = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "content_cache");
            if (!Directory.Exists(seed)) return;
            Directory.CreateDirectory(userCache);
            foreach (var f in Directory.GetFiles(seed, "*.cache"))
            {
                string dest = Path.Combine(userCache, Path.GetFileName(f));
                if (!File.Exists(dest)) File.Copy(f, dest);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { GD.PushWarning("[content] the shipped content cache was not copied: " + ex.Message); }
    }

    public static ContentBundle Content()
    {
        if (_content != null) return _content;
        foreach (var dir in new[]
        {
            ProjectSettings.GlobalizePath("res://../../content/base"),
            Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "content/base"),
        })
        {
            var full = Path.GetFullPath(dir);
            if (!Directory.Exists(full)) continue;
            var cache = ProjectSettings.GlobalizePath("user://content_cache");
            SeedContentCache(cache);
            var r = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([full], cache);
            if (!r.Success) throw new InvalidOperationException("content failed to load: " + r.Report);
            var db = r.Database; var mods = r.Manifests;
            // the user blueprint mod (saved by the dev blueprint editor) and the player's own blueprints (P8-MD-2: a mod, loaded after the base game and the others) are part of what regions are generated from;
            // the hash stays the base content's, so library worlds keep loading
            var userMod = Tools.BlueprintEditor.EditorLibrary.UserModDir;
            var problems = new List<Ravensguard.Sim.Construction.BlueprintProblem>();
            try { Ravensguard.Game.World.PlayerDesigns.MigrateLegacy(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { GD.PushWarning("player blueprints not moved: " + ex.Message); }
            bool hasUser = File.Exists(Path.Combine(userMod, "mod.json"));
            // P8-MD-1 (docs/modding/): every other folder of user://mods/ with a mod.json is a mod, loaded after the base game in folder-name order (their own dependencies and load_after reorder them),
            // before the user blueprint mod and the player's blueprints
            var thirdParty = ThirdPartyMods();
            string hash = r.Hash ?? "";
            if (hasUser || thirdParty.Count > 0 || Ravensguard.Sim.Construction.PlayerBlueprintMod.Exists(Ravensguard.Game.World.PlayerDesigns.Dir))
            {
                var others = new List<string>(thirdParty);
                if (hasUser) others.Add(userMod);
                var all = Ravensguard.Sim.Construction.PlayerBlueprintMod.Load(full, Ravensguard.Game.World.PlayerDesigns.Dir, others.Count > 0 ? others : null, BaseVocabulary.Create());
                for (int attempt = 0; !all.Success && thirdParty.Count > 0 && attempt < 8; attempt++)
                {
                    // a mod that does not load is left out whole, and the report says why; the player's blueprints, the base game and the other mods still load.
                    // The mods named by the errors' files go; an error with no file (a missing dependency, a cycle) takes them all.
                    var report = all.Result.Report;
                    var bad = thirdParty.Where(m => report.Errors.Any(e => e.Location is { File.Length: > 0 } l && Path.GetFullPath(l.File).StartsWith(m + Path.DirectorySeparatorChar, StringComparison.Ordinal))).ToList();
                    if (bad.Count == 0) bad = [.. thirdParty];
                    GD.PushWarning($"[mods] left out, {(bad.Count == 1 ? "it" : "they")} did not load: {string.Join(", ", bad.Select(Path.GetFileName))}\n{report}");
                    thirdParty = [.. thirdParty.Where(m => !bad.Contains(m))];
                    others = [.. thirdParty];
                    if (hasUser) others.Add(userMod);
                    all = Ravensguard.Sim.Construction.PlayerBlueprintMod.Load(full, Ravensguard.Game.World.PlayerDesigns.Dir, others.Count > 0 ? others : null, BaseVocabulary.Create());
                }
                if (all.Success) { db = all.Database; mods = all.Result.Manifests; problems.AddRange(all.Problems); }
                else GD.PushWarning("user blueprints not loaded: " + all.Result.Report);
                foreach (var w in all.Result.Report.Warnings) GD.Print("[mods] " + w);
                foreach (var p in problems) GD.PushWarning("[blueprints] " + p);
                if (thirdParty.Count > 0 && all.Success) hash = ModsHash(hash, thirdParty);       // a mod changes the content a world was made with: the save's hash says so, and the load report compares it
            }
            return _content = new ContentBundle(db, hash, full, [.. mods.Select(m => new Ravensguard.Sim.Save.ModEntry(m.Id, m.Version))], problems);
        }
        throw new InvalidOperationException("content/base not found");
    }

    public static NewGameDraft NewDraft()
    {
        var c = Content();
        var d = new NewGameDraft
        {
            Continent = ContinentSettings.LoadDefaults(c.Dir),
            History = HistorySettings.LoadDefaults(c.Dir).UseRulesV1(c.Db),                       // P6-F: a new world gets the Phase 6 history; a library world keeps the rules it was made with
            OriginId = Origins().FirstOrDefault()?.Id ?? "",
        };
        Reseed(d, (ulong)Random.Shared.Next(1, 99_999_999));
        return d;
    }

    public static void Reseed(NewGameDraft d, ulong seed)
    {
        d.Continent.Seed = seed;
        d.History.Seed = seed;
        d.WorldName = WorldLibrary.DefaultName(seed);
    }

    public static System.Collections.Generic.List<OriginDef> Origins() => Content().Db.All<OriginDef>().OrderBy(o => o.Order).ThenBy(o => o.Id, StringComparer.Ordinal).ToList();

    public static LoadedWorld? Cached(string id) => _cached?.Info.Id == id ? _cached : null;
    public static void Remember(LoadedWorld w) => _cached = w;
    public static void Forget(string id) { if (_cached?.Info.Id == id) _cached = null; }
}

/// <summary>A world creation or library load on a worker thread. The UI drains <see cref="Progress"/> every frame.</summary>
public sealed class WorldJob : IDisposable
{
    readonly CancellationTokenSource _cts = new();
    public ConcurrentQueue<WorldGenProgress> Progress { get; } = new();
    public LoadedWorld? Result { get; private set; }
    public Exception? Error { get; private set; }
    public bool Finished { get; private set; }

    void Report(WorldGenProgress p)
    {
        Progress.Enqueue(p);
        if (NewGameServices.ThrottleMsPerYear > 0 && p.Phase == WorldGenPhase.History && p.Entry == null) Thread.Sleep(NewGameServices.ThrottleMsPerYear);
    }

    static WorldJob Run(Func<WorldJob, LoadedWorld> work, Action<LoadedWorld>? discard = null)
    {
        var job = new WorldJob();
        Task.Run(() =>
        {
            try
            {
                var r = work(job);
                if (job._cts.IsCancellationRequested) { discard?.Invoke(r); throw new OperationCanceledException(); } // finished just as the player left: leave nothing behind
                job.Result = r;
            }
            catch (OperationCanceledException) { job.Error = new OperationCanceledException(); }
            catch (Exception e) { job.Error = e; }
            finally { job.Finished = true; }
        });
        return job;
    }

    public static WorldJob Create(string name, ContinentSettings cs, HistorySettings hs, string contentHash, string created)
    {
        var lib = NewGameServices.Library;
        return Run(j => lib.Create(name, cs, hs, contentHash, created, j.Report, j._cts.Token), w => { try { lib.Delete(w.Info.Id); } catch (Exception e) { GD.PushWarning("could not remove the cancelled world: " + e.Message); } });
    }

    public static WorldJob Open(string id, string contentHash)
    {
        var lib = NewGameServices.Library;
        return Run(j => lib.Load(id, contentHash, j.Report, j._cts.Token));
    }

    public void Cancel() => _cts.Cancel();
    public void Dispose() => _cts.Cancel();
}

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Ravensguard.Game.UI;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Diagnostics;

namespace Ravensguard.Game.Diagnostics;

/// <summary>
/// The game's side of crash report upload (release spec 3.3, decision D9 (c)): where the address comes from, the player's once-asked answer, and the upload on the next start after a crash.
/// <b>Nothing is sent unless an address is set and the player has chosen "always send".</b> The address is empty in this repository: the owner of a build sets it in <c>ravensguard/crash_report_url</c> (the project
/// file) or in a one-line <c>crash_report_url.txt</c> next to the game or in <c>user://</c> (a file wins over the project setting).
/// </summary>
public static class CrashUploadService
{
    static UploadChoiceStore? _choice;
    static CrashUploader? _uploader;
    static string Path(string sub) => ProjectSettings.GlobalizePath("user://" + sub);

    public static UploadChoiceStore Choice => _choice ??= new UploadChoiceStore(Path("profile"));

    /// <summary>The address set for this build, or null. Read each time (a file can be added while the game runs).</summary>
    public static Uri? Endpoint
    {
        get
        {
            string setting = ProjectSettings.GetSetting("ravensguard/crash_report_url", "").AsString();
            string file = ReadFirst(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "crash_report_url.txt"), Path("crash_report_url.txt"));
            return CrashEndpoint.Resolve(setting, file);
        }
    }

    static string ReadFirst(params string[] paths)
    {
        foreach (var p in paths)
        {
            try { if (File.Exists(p) && File.ReadAllText(p) is { } t && t.Trim().Length > 0) return t; } catch (IOException) { }
        }
        return "";
    }

    public static CrashUploader Uploader => _uploader ??= new CrashUploader(() => Endpoint, () => Choice.Current, new HttpCrashTransport(), Path("reports"), GameDiagnostics.BuildVersion);

    /// <summary>True when the one question should be put now: an address is set, the player has not answered, and the last session did not close properly.</summary>
    public static bool ShouldAskNow => CrashUploadPolicy.ShouldAsk(Endpoint, Choice.Current) && GameDiagnostics.LastCrashId != null;

    /// <summary>The player's answer. Yes also lets the game write report zips (they are what is sent) and sends what is waiting.</summary>
    public static void Answer(bool alwaysSend)
    {
        Choice.Set(alwaysSend ? UploadChoice.Always : UploadChoice.Never);
        GameDiagnostics.Info("report", "crash upload " + (alwaysSend ? "always" : "never"));
        if (alwaysSend) { if (!GameDiagnostics.Consent.IsGranted) GameDiagnostics.Consent.Accept(); StartUpload(); }
    }

    /// <summary>Settings: the option turned on or off (the same store, the same text version).</summary>
    public static void SetAlways(bool on)
    {
        Choice.Set(on ? UploadChoice.Always : UploadChoice.Never);
        GameDiagnostics.Info("report", "crash upload " + (on ? "always" : "never") + " (settings)");
        if (on) { if (!GameDiagnostics.Consent.IsGranted) GameDiagnostics.Consent.Accept(); StartUpload(); }
    }

    /// <summary>Posts the waiting crash reports on a worker. Does nothing without an address and a yes.</summary>
    public static void StartUpload()
    {
        if (!CrashUploadPolicy.MaySend(Endpoint, Choice.Current)) return;
        _ = Task.Run(async () =>
        {
            try
            {
                var results = await Uploader.RunAsync().ConfigureAwait(false);
                foreach (var r in results) GameDiagnostics.Info("report", "crash report " + r.State.ToString().ToLowerInvariant(), "tries=" + r.Attempts + (r.Reason.Length > 0 ? " why=" + r.Reason : ""));
            }
            catch (Exception ex) { GameDiagnostics.Warn("report", "crash upload failed: " + ex.GetType().Name); }
        });
    }

    /// <summary>At start: puts the question once if it applies, otherwise sends what is waiting when the player has said yes.</summary>
    public static void OnStart(ScreenRouter router)
    {
        if (ShouldAskNow) { router.Push(new CrashUploadScreen(router)); return; }
        StartUpload();
    }
}

/// <summary>The one question about crash reports (decision D9 (c)), with what is in the zip said plainly. Pushed at the title after a crash when an address is set; "No" is the first button and Esc.</summary>
public partial class CrashUploadScreen : Control
{
    readonly ScreenRouter _router;
    public CrashUploadScreen(ScreenRouter router) { _router = router; }

    public override void _Ready()
    {
        var m = UiKit.Margin(this, 48);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 12);
        m.AddChild(v);
        v.AddChild(UiKit.Title(L.T("cru_title")));
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(scroll);
        scroll.AddChild(UiKit.Body(L.T("cru_body")));
        var row = new HBoxContainer(); v.AddChild(row);
        var no = new Button { Text = L.T("cru_no") }; no.Pressed += () => Done(false); row.AddChild(no);
        var yes = new Button { Text = L.T("cru_yes") }; yes.Pressed += () => Done(true); row.AddChild(yes);
        no.GrabFocus();
    }

    void Done(bool yes)
    {
        CrashUploadService.Answer(yes);
        if (_router.Top == this) _router.Pop();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { Done(false); GetViewport().SetInputAsHandled(); }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Game.UI;
using Ravensguard.Sim.Access;

namespace Ravensguard.Game.Debug;

/// <summary>
/// The engine-side halves of the accessibility gates (accessibility-and-settings 5): AX-1 and AX-10 in the self test (no scene needed), AX-2 and AX-3 in the smoke (they need the router and its theme). The numbers
/// of the pure parts are in the sim project's tests; these check that the Game really reads and applies them.
/// </summary>
public static class AccessChecks
{
    // ------------------------------------------------------------------ self test: AX-1 and AX-10

    public static void SelfTest(Action<bool, string> check)
    {
        var keep = Settings.Data;
        try
        {
            // AX-1: every setting through the real config file and back; a missing file gives the defaults
            var all = new PlayerSettings
            {
                WindowMode = WindowMode.Borderless, ResolutionW = 1366, ResolutionH = 768, UiScale = 2, SmoothScaling = true, FrameCap = 120, VSync = false, TextSize = 2, NameplatesAlways = true, LogLineSpacing = 2,
                LogTextSize = 3, LogFilter = "a,b", Shake = ShakeLevel.Low, Flashes = false, SlowMotion = false, ReduceBlood = true, CameraFollow = 3, VolMaster = 70, VolMusic = 20, VolAmbience = 30, VolEffects = 40,
                VolInterface = 50, Mono = true, Captions = CaptionMode.All, CaptionSize = 3, Sprint = HoldMode.Toggle, Block = HoldMode.Toggle, OrderWheel = HoldMode.Toggle, MouseSensitivity = 180,
                PauseOnAnyInterrupt = true, SpeedCap = 2, WatchTakeBack = false, WatchSpeedCap = 8, WatchPauseMask = WatchKinds.AllMask,
            };
            Settings.Data = all with { };
            Settings.Save();
            Settings.Data = new PlayerSettings();
            Settings.Load();
            check(Settings.Data == all, "AX-1: settings written to user://settings.cfg did not read back equal");
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Settings.Path));
            Settings.Data = all with { };
            Settings.Load();
            check(Settings.Data == new PlayerSettings(), "AX-1: a missing settings file did not give the defaults");

            // the facades follow the settings at once
            Settings.Data = new PlayerSettings { Shake = ShakeLevel.Low };
            check(Math.Abs(Accessibility.ShakeScale(10f) - 4f) < 0.001f && Accessibility.FlashScale(1f) == 1f && Accessibility.TimeScale(0.4f) == 0.4f, "AX-2: low shake did not give 40 percent");
            Settings.Data.Shake = ShakeLevel.Off; Settings.Data.Flashes = false; Settings.Data.SlowMotion = false;
            check(Accessibility.ShakeScale(10f) == 0f && Accessibility.FlashScale(1f) == 0f && Accessibility.TimeScale(0.4f) == 1f, "AX-2: shake, flashes and slow motion off did not give nothing");
            check(AccessibilityFeedbackProbe(), "AX-2: the planner's settings do not follow the facade");

            // AX-10: every action rebound, one after the other, to the first key nobody it lives beside already has (what a player does with the capture prompt): no clash is ever missed and no conflict is left
            var map = KeyMap.CreateDefault();
            var pool = new List<Binding>();
            foreach (var mods in new[] { Mods.None, Mods.Ctrl, Mods.Alt, Mods.Shift, Mods.Ctrl | Mods.Alt, Mods.Ctrl | Mods.Shift, Mods.Alt | Mods.Shift, Mods.Ctrl | Mods.Alt | Mods.Shift })
            {
                for (var k = Key.F1; k <= Key.F24; k++) pool.Add(Binding.K(k, mods));
                for (var k = Key.A; k <= Key.Z; k++) pool.Add(Binding.K(k, mods));
                for (var k = Key.Key0; k <= Key.Key9; k++) pool.Add(Binding.K(k, mods));
                for (var k = Key.Kp0; k <= Key.Kp9; k++) pool.Add(Binding.K(k, mods));
                foreach (var k in new[] { Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End, Key.Pageup, Key.Pagedown, Key.Insert, Key.Delete, Key.Backspace, Key.Tab, Key.Comma, Key.Period, Key.Slash, Key.Semicolon, Key.Apostrophe, Key.Bracketleft, Key.Bracketright, Key.Backslash, Key.Minus, Key.Equal }) pool.Add(Binding.K(k, mods));
            }
            int unplaced = 0, rebound = 0;
            foreach (var a in map.Actions)
            {
                var nb = pool.FirstOrDefault(c => map.FindClashes(a, c).Count == 0);
                if (nb == default) { unplaced++; continue; }
                map.Rebind(a.Id, nb); rebound++;
            }
            check(unplaced == 0 && rebound == map.Actions.Count, $"AX-10: {unplaced} action(s) found no free binding of {map.Actions.Count}");
            check(map.FindConflicts().Count == 0, $"AX-10: rebinding every action left {map.FindConflicts().Count} conflict(s): {string.Join("; ", map.FindConflicts().Take(3))}");
            int shown = 0, missing = 0;
            foreach (var view in ControlsOverlay.Views())
            {
                var rows = ControlsOverlay.Rows(view, map);
                foreach (var id in view.Actions)
                {
                    var a = map.Find(id); if (a == null) continue;
                    var key = map.Get(id).FirstOrDefault(b => b.IsKeyboard);
                    if (key == default) continue;
                    shown++;
                    if (!rows.Any(r => r.Keys.Contains(key.Describe()))) missing++;
                }
            }
            check(shown > 200 && missing == 0, $"AX-10: the overlay did not show {missing} of {shown} rebound keys");
            // attack and block are rebindable actions, not the mouse buttons
            check(map.Find("combatstance.attack") != null && map.Find("combatstance.block") != null, "AX-10: attack and block are not actions");
            // a clash is warned about and refused: another action's key is not taken silently
            var clean = KeyMap.CreateDefault();
            check(clean.FindClashes(clean.Find("world.pause")!, clean.Get("world.map")[0]).Count > 0, "AX-10: binding a key another action has gave no warning");
        }
        finally { Settings.Data = keep; }
    }

    /// <summary>The planner's view of the toggles is the facade (FL-12): with the three effects off it plans no shake, flash or slow motion.</summary>
    static bool AccessibilityFeedbackProbe()
    {
        var f = World.Combat.AccessibilityFeedback.Instance;
        return !f.ShakeOn && !f.FlashesOn && !f.SlowMotionOn && !f.CaptionsOn;
    }

    // ------------------------------------------------------------------ smoke: AX-2 and AX-3

    static async Task Frames(SceneTree tree, int n) { for (int i = 0; i < n; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame); }

    /// <summary>AX-2: text size, shake, flashes and slow motion change with the screen open and no restart. AX-3: at 960 x 540 with the largest text no label of the main menu, the settings tabs or the controls overlay is clipped.</summary>
    public static async Task Smoke(SceneTree tree, ScreenRouter router)
    {
        var win = tree.Root;
        var keep = Settings.Data with { };
        var oldSize = win.Size;
        try
        {
            Settings.Data = new PlayerSettings();
            Settings.Commit(win);
            // AX-2
            var screen = new SettingsScreen(router);
            router.Push(screen); await Frames(tree, 2);
            int normal = router.Theme.DefaultFontSize, title0 = router.Theme.GetFontSize("font_size", "TitleLabel");
            Settings.Data.TextSize = 2; Settings.Commit(win); await Frames(tree, 2);
            Need(normal == 16 && router.Theme.DefaultFontSize == 24 && router.Theme.GetFontSize("font_size", "TitleLabel") == 48 && title0 == 32, "AX-2: the text size did not change with the screen open");
            Need(screen.GetThemeDefaultFontSize() == 24, "AX-2: the open settings screen did not take the larger text");
            Settings.Data.TextSize = 1; Settings.Commit(win); await Frames(tree, 1);
            Need(router.Theme.DefaultFontSize == 20, "AX-2: the large step is not 20");
            Settings.Data.TextSize = 0; Settings.Data.Shake = ShakeLevel.On; Settings.Data.Flashes = true; Settings.Data.SlowMotion = true; Settings.Commit(win);
            Need(Accessibility.ShakeScale(8f) == 8f && Accessibility.FlashScale(1f) == 1f && Accessibility.TimeScale(0.35f) == 0.35f, "AX-2: the defaults are not full effects");
            Settings.Data.Shake = ShakeLevel.Off; Settings.Commit(win);
            Need(Accessibility.ShakeScale(8f) == 0f, "AX-2: shake off did not apply at once");
            Settings.Data.Flashes = false; Settings.Commit(win);
            Need(Accessibility.FlashScale(1f) == 0f, "AX-2: flashes off did not apply at once");
            Settings.Data.SlowMotion = false; Settings.Commit(win);
            Need(Accessibility.TimeScale(0.35f) == 1f, "AX-2: slow motion off did not apply at once");
            Settings.Data.FrameCap = 30; Settings.Commit(win);
            Need(Engine.MaxFps == 30, "AX-2: the frame cap did not apply at once");
            Settings.Data.UiScale = 0; Settings.Data.SmoothScaling = true; win.Size = new Vector2I(1366, 768); Settings.Commit(win);
            Need(Math.Abs(win.ContentScaleFactor - 1.4222f) < 0.01f, $"AX-2: smooth scaling at 1366 x 768 gave {win.ContentScaleFactor}, not 1.42");
            router.Pop(); await Frames(tree, 1);

            // AX-3: 960 x 540, the largest text, smooth scaling off so the layout is 960 x 540 exactly
            Settings.Data = new PlayerSettings { TextSize = PseudoTranslation.Active ? 0 : 2, UiScale = 1 };       // P8-LC-1: in the pseudo-locale pass the text is the normal size (the pseudo-locale is the stress, not the text step)
            Settings.Commit(win);
            router.AnchorRight = 0; router.AnchorBottom = 0; router.OffsetLeft = 0; router.OffsetTop = 0; router.OffsetRight = 960; router.OffsetBottom = 540;      // a headless window cannot be resized: the router is made 960 x 540 instead
            await Frames(tree, 2);
            Need(router.Size == new Vector2(960, 540), $"AX-3: the router is {router.Size}, not 960 x 540");
            int controls = 0, pages = 0; var bad = new List<string>(); var english = new List<string>();
            var menu = new MainMenu(router); router.Push(menu); await Frames(tree, 3);
            controls += Clipped(menu, new Vector2(960, 540), bad); PlainEnglish(menu, english); pages++;
            router.Pop(); await Frames(tree, 1);
            var settings = new SettingsScreen(router); router.Push(settings); await Frames(tree, 3);
            for (int t = 0; t < settings.Tabs.GetTabCount(); t++)
            {
                settings.Tabs.CurrentTab = t; await Frames(tree, 3);
                controls += Clipped(settings, new Vector2(960, 540), bad); PlainEnglish(settings, english); pages++;
            }
            router.Pop(); await Frames(tree, 1);
            ControlsOverlay.Open(router, "world"); await Frames(tree, 3);
            controls += Clipped(router.Top!, new Vector2(960, 540), bad); PlainEnglish(router.Top!, english); pages++;
            router.Pop(); await Frames(tree, 1);
            // P8-CX-2: the defeat screen with six links and the Journal's Ambitions tab, at the floor size with the largest text
            var links = Enumerable.Range(1, 6).Select(i => new Ravensguard.Sim.Onboarding.DefeatLink(new Ravensguard.Sim.Core.EntityId((ulong)i), "wounded", i % 2 == 0 ? Ravensguard.Sim.Core.CauseKind.Wound : Ravensguard.Sim.Core.CauseKind.Famine, i % 2 == 0 ? "lesson_wound" : "lesson_famine", i % 2 == 0 ? "man.bandages" : "man.famine")).ToList();
            var defeat = new DefeatScreen(router, links, id => "A line of the chronicle that is long enough to wrap onto a second line when the text is large, number " + id.Value, id => id, _ => { }, () => { });
            router.Push(defeat); await Frames(tree, 3);
            controls += Clipped(defeat, new Vector2(960, 540), bad); pages++;
            Need(defeat.LinkCount is >= 3 and <= 6, "CX-11: the defeat screen shows " + defeat.LinkCount + " links");
            router.Pop(); await Frames(tree, 1);
            var tab = new Ravensguard.Sim.Characters.AmbitionTabView(true, "regain_honour", "Regain your honour", "Win back the name you lost, in front of the people who took it.", "start",
                [new("a", "Find a patron", "Someone with a banner must vouch for you.", 1000, Ravensguard.Sim.Characters.AmbitionStepState.Done, "", false), new("b", "Earn a warhorse", "", 400, Ravensguard.Sim.Characters.AmbitionStepState.Current, "has_item", true), new("c", "Be knighted", "", 0, Ravensguard.Sim.Characters.AmbitionStepState.Later, "", false)],
                [("earn_a_fief", "Earn a fief")], [("x", "A first ambition")]);
            var amb = new AmbitionsScreen(router, () => tab, () => { }, () => { }, () => { });
            router.Push(amb); await Frames(tree, 3);
            controls += Clipped(amb, new Vector2(960, 540), bad); pages++;
            router.Pop(); await Frames(tree, 1);
            Need(english.Count == 0, "LC-3: English left in the pseudo-locale on the menu, the settings tabs or the controls overlay: " + string.Join(" | ", english.Take(8)));
            Need(bad.Count == 0, "AX-3: clipped labels at 960 x 540 with the largest text: " + string.Join(" | ", bad.Take(8)));
            GD.Print($"access smoke: ok (AX-2 live changes; AX-3 {controls} text controls on {pages} pages at 960x540, largest text, {bad.Count} clipped)");
        }
        finally
        {
            router.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            Settings.Data = keep; win.Size = oldSize; Settings.Commit(win);
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Settings.Path));
        }
    }

    /// <summary>Key names the engine writes in English (they are not rows of en.csv); a word of these is not English left in a translation.</summary>
    static readonly Lazy<HashSet<string>> EngineKeyWords = new(() => [.. Enum.GetValues<Key>().SelectMany(k => System.Text.RegularExpressions.Regex.Matches(OS.GetKeycodeString(k), "[A-Za-z]{3,}").Select(m => m.Value))]);

    /// <summary>
    /// P8-LC-1 (LC-3): in the pseudo-locale every row has no ASCII letter left, so a text control that still shows a word of three letters or more is English that never went through the table (key names the engine writes are
    /// allowed). Only the pages whose words are all rows (the menu, the settings, the controls overlay) are read: others show names and numbers from the world. Does nothing outside the pseudo-locale.
    /// </summary>
    static void PlainEnglish(Node root, List<string> found)
    {
        if (!PseudoTranslation.Active) return;
        void Walk(Node n)
        {
            if (n is CanvasItem { Visible: false }) return;
            string? text = n switch { Label l => l.Text, Button b => b.Text, RichTextLabel r => r.Text, LineEdit e => e.PlaceholderText, _ => null };
            if (!string.IsNullOrEmpty(text))
            {
                string plain = System.Text.RegularExpressions.Regex.Replace(text, @"\[/?[a-z_]+(?:[= ][^\]]*)?\]", "");
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(plain, "[A-Za-z]{3,}"))
                    if (!EngineKeyWords.Value.Contains(m.Value) && !(m.Value.Length == 3 && m.Value.StartsWith("F") && char.IsDigit(m.Value[1]))) { found.Add($"{n.GetType().Name} '{Trim(plain)}' ({m.Value})"); break; }
            }
            foreach (var child in n.GetChildren()) Walk(child);
        }
        Walk(root);
    }

    static void Need(bool ok, string what) { if (!ok) throw new Exception(what); }

    /// <summary>
    /// The text controls of a visible screen that do not fit the 960 x 540 layout: one that ends past the right edge, one whose text is wider than itself (a label that neither wraps nor has room), and, outside a
    /// scroll area, one that ends below the bottom. Scroll areas are allowed to be taller than the screen: that is what they are for. Returns how many text controls were looked at.
    /// </summary>
    static int Clipped(Node root, Vector2 screen, List<string> bad)
    {
        int seen = 0;
        void Walk(Node n, bool inScroll)
        {
            if (n is CanvasItem { Visible: false }) return;
            if (n is Control c && c.IsVisibleInTree())
            {
                bool tab = n is TabContainer;
                string? text = c switch { Label l => l.Text, Button b => b.Text, _ => null };
                if (!string.IsNullOrEmpty(text) && c.Size.X > 0 && c.Size.Y > 0)
                {
                    seen++;
                    var r = c.GetGlobalRect();
                    if (r.End.X > screen.X + 1) bad.Add($"{n.GetType().Name} '{Trim(text)}' ends at x={r.End.X:0}");
                    if (!inScroll && r.End.Y > screen.Y + 1) bad.Add($"{n.GetType().Name} '{Trim(text)}' ends at y={r.End.Y:0}");
                    if (c is Label { AutowrapMode: TextServer.AutowrapMode.Off, ClipText: false } lab)
                    {
                        var font = lab.GetThemeFont("font"); int fs = lab.GetThemeFontSize("font_size");
                        float w = font.GetStringSize(lab.Text, HorizontalAlignment.Left, -1, fs).X;
                        if (w > lab.Size.X + 2) bad.Add($"Label '{Trim(text)}' needs {w:0} px and has {lab.Size.X:0}");
                    }
                }
                _ = tab;
            }
            bool scrolls = inScroll || n is ScrollContainer;
            foreach (var child in n.GetChildren()) Walk(child, scrolls);
        }
        Walk(root, false);
        return seen;
    }

    static string Trim(string s) => s.Length > 28 ? s[..28] + "..." : s;
}

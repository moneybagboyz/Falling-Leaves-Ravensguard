using System.Text.RegularExpressions;
using Ravensguard.Content;
using Ravensguard.Sim.Access;
using Ravensguard.Sim.Combat.Flavour;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Combat;
using Ravensguard.Sim.Combat.Resolver2;
using Ravensguard.Sim.Combat.Wounds;
using Ravensguard.Sim.Tests.Dialogue;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Economy;

namespace Ravensguard.Sim.Tests.Access;

/// <summary>accessibility-and-settings 5: AX-1, AX-2, AX-4, AX-5, AX-7, AX-8, AX-9 and AX-10 (AX-6 is in <see cref="AccessFightTests"/>; AX-2 and AX-3 also have the Game's smoke checks). Keyboard and mouse only: the pad rows wait for after 1.0 (D5).</summary>
public class AccessibilityTests
{
    // ------------------------------------------------------------------ AX-1 settings round trip

    static PlayerSettings Everything() => new()
    {
        WindowMode = WindowMode.Borderless, ResolutionW = 1366, ResolutionH = 768, UiScale = 2, SmoothScaling = true, FrameCap = 120, VSync = false,
        TextSize = 2, NameplatesAlways = true, LogLineSpacing = 2, LogTextSize = 3, LogFilter = "hits,deaths\nsecond line",
        Shake = ShakeLevel.Low, Flashes = false, SlowMotion = false, ReduceBlood = true, CameraFollow = 3,
        VolMaster = 80, VolMusic = 10, VolAmbience = 35, VolEffects = 65, VolInterface = 0, Mono = true, Captions = CaptionMode.All, CaptionSize = 3,
        Sprint = HoldMode.Toggle, Block = HoldMode.Toggle, OrderWheel = HoldMode.Toggle, MouseSensitivity = 150,
        PauseOnAnyInterrupt = true, SpeedCap = 4, WatchTakeBack = false, WatchSpeedCap = 2, WatchPauseMask = WatchKinds.Losing | WatchKinds.AmmoOut,
    };

    [Fact]
    public void AX1_EverySettingIsWrittenAndReadBackEqual_AMissingFileGivesDefaults_ABadValueIsSnapped()
    {
        var all = Everything();
        Assert.NotEqual(new PlayerSettings(), all);
        Assert.Equal(all, PlayerSettings.FromText(all.ToText()));
        var pairs = all.ToPairs().ToDictionary(p => p.Key, p => p.Value);
        Assert.Equal(all, PlayerSettings.FromPairs(pairs));
        // every property of the record is in the file (a new setting cannot be forgotten)
        var props = typeof(PlayerSettings).GetProperties().Where(p => p.DeclaringType == typeof(PlayerSettings) && p.CanWrite && p.Name != "EqualityContract").Select(p => p.Name).ToList();
        Assert.Equal(props.Count, pairs.Count);
        Assert.Equal(pairs.Count, all.ToPairs().Select(p => p.Key).Distinct().Count());
        // a missing file, an empty one and rubbish give the defaults
        Assert.Equal(new PlayerSettings(), PlayerSettings.FromText(null));
        Assert.Equal(new PlayerSettings(), PlayerSettings.FromText(""));
        Assert.Equal(new PlayerSettings(), PlayerSettings.FromText("not a settings file\n=\n===x"));
        // out-of-range and unparsable values snap to something the screen can show
        var bad = PlayerSettings.FromText("display/ui_scale=99\ndisplay/frame_cap=77\ntext/size=-4\naccessibility/shake=9\naudio/master=250\ncontrols/mouse_sensitivity=3\nwatch/speed_cap=3\nassists/speed_cap=x\ndisplay/vsync=maybe");
        Assert.Equal(3, bad.UiScale); Assert.Equal(60, bad.FrameCap); Assert.Equal(0, bad.TextSize); Assert.Equal(ShakeLevel.Off, bad.Shake);
        Assert.Equal(100, bad.VolMaster); Assert.Equal(50, bad.MouseSensitivity); Assert.Equal(4, bad.WatchSpeedCap); Assert.Equal(0, bad.SpeedCap); Assert.True(bad.VSync);
        // the Phase 4 file (boolean screen shake and captions) still reads
        var old = PlayerSettings.FromText("accessibility/screen_shake=false\naccessibility/captions=true\naccessibility/flashes=false");
        Assert.Equal(ShakeLevel.Off, old.Shake); Assert.Equal(CaptionMode.Important, old.Captions); Assert.False(old.Flashes);
        // settings are the profile's: nothing here is a world setting
        Assert.DoesNotContain(all.ToPairs(), p => p.Key.Contains("parry", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AX1_TheGameKeepsItsSettingsInTheConfigFileAndNotInTheSave()
    {
        string game = Path.Combine(TalkKit.Root(), "src", "Ravensguard.Game");
        var src = File.ReadAllText(Path.Combine(game, "scripts", "Settings.cs"));
        Assert.Contains("user://settings.cfg", src);
        // no Sim save type names a PlayerSettings value
        foreach (var f in Directory.EnumerateFiles(Path.Combine(TalkKit.Root(), "src", "Ravensguard.Sim", "Save"), "*.cs", SearchOption.AllDirectories))
            Assert.DoesNotContain("PlayerSettings", File.ReadAllText(f));
    }

    // ------------------------------------------------------------------ AX-2 applied at once (the numbers; the Game's smoke checks the engine side)

    sealed class Live : IFeedbackSettings
    {
        public bool ShakeOn { get; set; } = true; public bool FlashesOn { get; set; } = true; public bool SlowMotionOn { get; set; } = true; public bool CaptionsOn { get; set; }
        public bool ReduceBlood { get; set; } public bool CaptionsAll { get; set; }
    }

    [Fact]
    public void AX2_TheMotionAndCaptionTogglesAreReadLive_ByThePlannerAndTheNumbers()
    {
        var fx = new Combat.Flavour.FlavourFixture();
        var s = new Combat.Flavour.Synth().Person(0, "Aldric", 0).Person(1, "Bram", 1);
        int hit = s.Blow(1, 0, "great_axe", "steel", AttackKinds.Edge, "hacks", "axe", "neck", null, [s.Layer("skin", LayerOutcome.Cut)], [s.W("neck", "muscle", WoundFlags.Severed | WoundFlags.ArteryHit, "carotid_artery")]);
        var live = new Live();
        var planner = new FeedbackPlanner(s.Log, fx.Audio, live);
        var on = planner.Plan(s.Log.Lines[hit], true);
        Assert.True(on.ShakePx > 0 && on.FlashMs > 0 && on.SlowMotion && on.Caption.Length == 0);
        live.ShakeOn = false; live.FlashesOn = false; live.SlowMotionOn = false; live.CaptionsOn = true;       // the same planner, the next line: no restart
        var off = planner.Plan(s.Log.Lines[hit], true);
        Assert.True(off.ShakePx == 0 && off.FlashMs == 0 && !off.SlowMotion && off.Caption.Length > 0);
        // shake has three levels and the low one is in between
        Assert.Equal(1000, MotionPolicy.ShakePermille(ShakeLevel.On)); Assert.Equal(400, MotionPolicy.ShakePermille(ShakeLevel.Low)); Assert.Equal(0, MotionPolicy.ShakePermille(ShakeLevel.Off));
        Assert.Equal(8, MotionPolicy.ShakePx(8, ShakeLevel.On)); Assert.Equal(3, MotionPolicy.ShakePx(8, ShakeLevel.Low)); Assert.Equal(0, MotionPolicy.ShakePx(8, ShakeLevel.Off));
        // text size steps
        Assert.Equal([16, 20, 24], new[] { 0, 1, 2 }.Select(DisplayMath.FontSize));
        Assert.Equal(0, DisplayMath.LogSpacingPx(0)); Assert.Equal(4, DisplayMath.LogSpacingPx(2));
        // the window scale: whole by default, exact with smooth scaling, fixed when chosen, for any window size
        Assert.Equal(1000, DisplayMath.ScaleMilli(1366, 768, 0, false)); Assert.Equal(1422, DisplayMath.ScaleMilli(1366, 768, 0, true));
        Assert.Equal(2000, DisplayMath.ScaleMilli(1920, 1080, 0, false)); Assert.Equal(2000, DisplayMath.ScaleMilli(1920, 1080, 0, true));
        Assert.Equal(1111, DisplayMath.ScaleMilli(2560, 600, 0, true));                                      // the narrower of the two ratios wins on an ultrawide
        Assert.Equal(3000, DisplayMath.ScaleMilli(800, 600, 3, true)); Assert.Equal(1000, DisplayMath.ScaleMilli(640, 360, 0, true));
        Assert.Equal(4000, DisplayMath.ScaleMilli(7680, 4320, 0, true));
        // the speed caps and the interrupt assist
        Assert.Equal(4, SpeedAssist.Capped(8, 4)); Assert.Equal(2, SpeedAssist.Capped(2, 4)); Assert.Equal(8, SpeedAssist.Capped(8, 0)); Assert.Equal(0, SpeedAssist.Capped(0, 2));
        Assert.Equal(2, SpeedAssist.WatchCap(4, 2)); Assert.Equal(4, SpeedAssist.WatchCap(4, 8)); Assert.Equal(4, SpeedAssist.WatchCap(8, 4));
        Assert.True(SpeedAssist.Pauses(false, true)); Assert.False(SpeedAssist.Pauses(false, false)); Assert.True(SpeedAssist.WatchPauses(WatchKinds.DefaultMask, WatchKinds.Danger)); Assert.False(SpeedAssist.WatchPauses(WatchKinds.DefaultMask, WatchKinds.Losing));
    }

    // ------------------------------------------------------------------ AX-5 hold or toggle

    [Fact]
    public void AX5_AToggleStaysUpWithNoKeyHeld_AHoldDropsOnRelease()
    {
        var block = new HoldToggle(HoldMode.Toggle);
        Assert.False(block.Active);
        Assert.True(block.Feed(true));                       // press: up
        for (int i = 0; i < 10; i++) Assert.True(block.Feed(true));          // held down for frames: not flipped again
        Assert.True(block.Feed(false));                      // release: still up, no key held
        for (int i = 0; i < 20; i++) Assert.True(block.Feed(false));
        // the second press switches it off
        var t = new HoldToggle(HoldMode.Toggle);
        t.Feed(true); t.Feed(false); Assert.True(t.Active);
        t.Feed(true); Assert.False(t.Active); t.Feed(false); Assert.False(t.Active);

        var hold = new HoldToggle(HoldMode.Hold);
        Assert.True(hold.Feed(true)); Assert.True(hold.Feed(true)); Assert.False(hold.Feed(false)); Assert.False(hold.Active);
        // changing the mode drops whatever was on, and Reset ends a toggle (a fight ends)
        var m = new HoldToggle(HoldMode.Toggle); m.Feed(true); m.Feed(false); Assert.True(m.Active);
        m.SetMode(HoldMode.Hold); Assert.False(m.Active);
        m.SetMode(HoldMode.Toggle); m.Feed(true); m.Feed(false); m.Reset(); Assert.False(m.Active);
        // the defaults keep today's behaviour: all three are holds
        var d = new PlayerSettings(); Assert.Equal([HoldMode.Hold, HoldMode.Hold, HoldMode.Hold], new[] { d.Sprint, d.Block, d.OrderWheel });
    }

    // ------------------------------------------------------------------ AX-7 the assist is saved

    [Fact]
    public void AX7_TheEighthValueRoundTrips_ASevenValueArrayReadsAs1000_IronmanRefusesAChange()
    {
        var d = Difficulty.Default;
        Assert.Equal(1000, d.ParryAssistPm); Assert.True(d.IsDefault); Assert.Equal(6, d.ToArray().Length);                  // a default world keeps its bytes
        foreach (int pm in Difficulty.ParryAssistChoices)
        {
            var back = Difficulty.FromArray((d with { ParryAssistPm = pm }).ToArray());
            Assert.Equal(pm, back.ParryAssistPm); Assert.Equal(100, back.IndustryOutputPct);
        }
        Assert.Equal(8, (d with { ParryAssistPm = 2000 }).ToArray().Length);
        Assert.Equal(7, (d with { IndustryOutputPct = 300 }).ToArray().Length);
        var both = d with { IndustryOutputPct = 400, ParryAssistPm = 1500 };
        Assert.Equal(both, Difficulty.FromArray(both.ToArray()));
        Assert.False((d with { ParryAssistPm = 1500 }).IsDefault);
        // a seven-value save (every save before this part) reads as 1,000; a wild eighth value snaps
        var seven = (d with { IndustryOutputPct = 200, Plague = PlagueSeverity.Rare }).ToArray();
        Assert.Equal(7, seven.Length); Assert.Equal(1000, Difficulty.FromArray(seven).ParryAssistPm); Assert.Equal(200, Difficulty.FromArray(seven).IndustryOutputPct);
        Assert.Equal(2000, Difficulty.FromArray([.. seven, 99]).ParryAssistPm); Assert.Equal(1000, Difficulty.FromArray([.. seven, -5]).ParryAssistPm);
        // the window arithmetic: ticks x pm / 1000 rounded up
        Assert.Equal(4, Difficulty.ParryWindowTicks(4, 1000)); Assert.Equal(6, Difficulty.ParryWindowTicks(4, 1500)); Assert.Equal(8, Difficulty.ParryWindowTicks(4, 2000));
        Assert.Equal(5, Difficulty.ParryWindowTicks(3, 1500));                                                              // 4.5 up
        Assert.Equal(4, Difficulty.ParryWindowTicks(4, 500));                                                               // never narrower than the calibrated window

        // it round trips through a save, is changed outside Ironman with a chronicle row and a log row, and Ironman refuses it
        var w = EconFixture.WorldWith(EconFixture.NewEconomy());
        Assert.False(WorldSave.Capture(w, EconFixture.ContentHash, "0.1.0").Sections.ContainsKey(DifficultySave.SectionName));
        var at = GameTime.FromCalendar(5, Season.Autumn, 3, 9);
        Assert.True(w.ChangeDifficulty(w.Difficulty with { ParryAssistPm = 2000 }, at));
        Assert.Single(w.Chronicle.ByType("difficulty_changed")); Assert.Equal(2000, w.Difficulty.ParryAssistPm); Assert.Single(w.DifficultyLog);
        var file = WorldSave.Capture(w, EconFixture.ContentHash, "0.1.0");
        Assert.Equal(SaveFormat.CurrentVersion, file.Header.FormatVersion); Assert.Equal(8, SaveFormat.CurrentVersion);        // saves stay v8: the section is optional and the array longer
        var restored = WorldSave.Restore(SaveCodec.Decode(SaveCodec.Encode(file)), EconFixture.Content, EconFixture.ContentHash);
        Assert.Equal(2000, restored.Difficulty.ParryAssistPm); Assert.Equal(w.Difficulty, restored.Difficulty);
        Assert.Equal(SaveCodec.Encode(file), SaveCodec.Encode(WorldSave.Capture(restored, EconFixture.ContentHash, "0.1.0")));
        // back to normal: nothing special to write, the history keeps both
        Assert.True(w.ChangeDifficulty(w.Difficulty with { ParryAssistPm = 1000 }, at)); Assert.Equal(2, w.DifficultyLog.Count);
        // Ironman: fixed at the start
        var iron = EconFixture.WorldWith(EconFixture.NewEconomy()); iron.Difficulty = Difficulty.Default with { Ironman = true, ParryAssistPm = 1500 };
        Assert.False(iron.ChangeDifficulty(iron.Difficulty with { ParryAssistPm = 2000 }, at));
        Assert.Equal(1500, iron.Difficulty.ParryAssistPm); Assert.Empty(iron.Chronicle.ByType("difficulty_changed")); Assert.Empty(iron.DifficultyLog);
    }

    // ------------------------------------------------------------------ AX-8 colour-blind safety

    [Fact]
    public void AX8_EveryFactionPairIsAtLeast20Apart_UnderEachSimulation_AndByShape_AndEveryStateColourHasAnIcon()
    {
        var c = FactionPalette.Colours;
        Assert.True(c.Length >= 8, "the palette holds fewer than 8 factions");
        Assert.Equal(c.Length, FactionPalette.Shapes.Length);
        Assert.Equal(c.Length, c.Distinct().Count()); Assert.Equal(c.Length, FactionPalette.Shapes.Distinct().Count());
        double worst = 1000; string at = "";
        for (int i = 0; i < c.Length; i++)
            for (int j = i + 1; j < c.Length; j++)
                foreach (var v in ColourVision.Views)
                {
                    double de = ColourVision.Distance(c[i], c[j], v);
                    if (de < worst) { worst = de; at = $"{i}/{j} under {v}"; }
                    Assert.True(de >= FactionPalette.MinDeltaE, $"factions {i} and {j} are {de:0.0} apart under {v}");
                }
        Assert.True(worst >= FactionPalette.MinDeltaE, at);
        // the simulation itself: red-green dichromacy folds red and green together, and normal sight is left alone
        var (r, g, b) = ColourVision.Simulate(0xFF0000, Cvd.Normal); Assert.True(Math.Abs(r - 255) < 0.5 && g < 0.5 && b < 0.5);
        Assert.True(ColourVision.Distance(0xC03030, 0x30A030, Cvd.Normal) > 3 * ColourVision.Distance(0xC03030, 0x30A030, Cvd.Deuteranopia));
        Assert.InRange(ColourVision.DeltaE2000((50, 2.6772, -79.7751), (50, 0, -82.7485)), 2.0424, 2.0426);        // Sharma, Wu and Dalal's first row
        Assert.InRange(ColourVision.DeltaE2000((50, 2.5, 0), (73, 25, -18)), 27.1491, 27.1493);                    // and a row with a large difference
        // faction i takes colour i and shape i, and the shapes differ pairwise too
        for (int i = 0; i < c.Length; i++) { Assert.Equal(c[i], FactionPalette.ColourOf(i)); Assert.Equal(FactionPalette.Shapes[i], FactionPalette.ShapeOf(i)); }
        // every state colour has an icon, and no two states share one
        Assert.Equal(["good", "warning", "bad", "seen", "unseen"], FactionPalette.States.Select(s => s.Id));
        Assert.All(FactionPalette.States, s => Assert.False(string.IsNullOrEmpty(s.Icon)));
        var en = TalkKit.EnCsv();
        Assert.All(FactionPalette.States, s => Assert.True(en.ContainsKey("ax_state_" + s.Id), "ax_state_" + s.Id));       // the colour key names them
        Assert.Equal(FactionPalette.States.Length, FactionPalette.States.Select(s => s.Icon).Distinct().Count());
        // the faction colours the map draws are these (the old golden-angle hues are gone from realms)
        var map = File.ReadAllText(Path.Combine(TalkKit.Root(), "src", "Ravensguard.Game", "UI", "NewGame", "ContinentMap.cs"));
        Assert.Contains("FactionPalette.ColourOf(idx)", map); Assert.Contains("FactionPalette.ShapeOf(r.Index)", map);
    }

    // ------------------------------------------------------------------ AX-9 captions

    [Fact]
    public void AX9_EveryImportantAudioRowHasACaptionKeyThatResolves_AndOffScreenSoundsPointToTheirEdge()
    {
        var fx = new Combat.Flavour.FlavourFixture();
        var important = fx.Audio.Where(a => a.Important).ToList();
        Assert.True(important.Count >= 10, $"{important.Count} important rows");
        foreach (var a in important)
        {
            Assert.False(a.Silent, a.Id + " is silent but marked important");
            Assert.True(a.Caption.Length > 0, a.Id + " is important and has no caption");
            Assert.True(fx.En.TryGetValue(a.Caption, out var text) && text.Length > 0, a.Id + ": caption key " + a.Caption + " is not in en.csv");
        }
        foreach (var a in fx.Audio.Where(a => a.Caption.Length > 0)) Assert.True(fx.En.ContainsKey(a.Caption), a.Id);
        // the sounds that matter are marked: a death, a bone breaking, a parry, an arrow, a horn
        foreach (var id in new[] { "combat.death", "combat.bone.break", "combat.parry", "combat.arrow.hit", "combat.horn", "combat.scream" }) Assert.Contains(important, a => a.Id == id);
        // the caption mode: off shows nothing, important only those rows, all every row with a caption
        Assert.False(CaptionRules.Shows(CaptionMode.Off, true)); Assert.True(CaptionRules.Shows(CaptionMode.Important, true)); Assert.False(CaptionRules.Shows(CaptionMode.Important, false));
        Assert.True(CaptionRules.Shows(CaptionMode.All, false));
        // the planner honours it on a real blow: a sever is important; the plain thud is only in "all"
        var s = new Combat.Flavour.Synth().Person(0, "A", 0).Person(1, "B", 1);
        int sever = s.Blow(1, 0, "great_axe", "steel", AttackKinds.Edge, "hacks", "axe", "neck", null, [s.Layer("skin", LayerOutcome.Cut)], [s.W("neck", "muscle", WoundFlags.Severed | WoundFlags.ArteryHit, "carotid_artery")]);
        int flesh = s.Blow(0, 1, "axe", "iron", AttackKinds.Edge, "hacks", "axe", "upper_arm_l", null, [s.Layer("muscle", LayerOutcome.Cut)], [s.W("upper_arm_l", "muscle")]);
        var imp = new FeedbackPlanner(s.Log, fx.Audio, new FeedbackSettings(CaptionsOn: true));
        var all = new FeedbackPlanner(s.Log, fx.Audio, new FeedbackSettings(CaptionsOn: true, CaptionsAll: true));
        Assert.True(imp.Plan(s.Log.Lines[sever], true).Caption.Length > 0);
        Assert.Equal("", imp.Plan(s.Log.Lines[flesh], true).Caption);
        Assert.Equal("fl_cap_blow", all.Plan(s.Log.Lines[flesh], true).Caption);
        Assert.Equal("", new FeedbackPlanner(s.Log, fx.Audio, new FeedbackSettings(CaptionsOn: false, CaptionsAll: true)).Plan(s.Log.Lines[sever], true).Caption);
        // off screen: the arrow points to the edge the sound lies beyond; on screen there is none
        Assert.Equal(CaptionRules.Edge.None, CaptionRules.ArrowFor(0, 0, 480, 270)); Assert.Equal(CaptionRules.Edge.None, CaptionRules.ArrowFor(480, -270, 480, 270));
        Assert.Equal(CaptionRules.Edge.Left, CaptionRules.ArrowFor(-600, 40, 480, 270)); Assert.Equal(CaptionRules.Edge.Right, CaptionRules.ArrowFor(900, -100, 480, 270));
        Assert.Equal(CaptionRules.Edge.Up, CaptionRules.ArrowFor(100, -400, 480, 270)); Assert.Equal(CaptionRules.Edge.Down, CaptionRules.ArrowFor(-50, 600, 480, 270));
        Assert.Equal(CaptionRules.Edge.Right, CaptionRules.ArrowFor(700, 400, 480, 270));                                   // the larger overshoot wins (220 against 130)
        Assert.Equal(["<", ">", "^", "v", ""], new[] { CaptionRules.Edge.Left, CaptionRules.Edge.Right, CaptionRules.Edge.Up, CaptionRules.Edge.Down, CaptionRules.Edge.None }.Select(CaptionRules.Glyph));
        // the game draws the arrow and the size (source check: the Godot side has no test host)
        var fb = File.ReadAllText(Path.Combine(TalkKit.Root(), "src", "Ravensguard.Game", "World", "Combat", "FightFeedback.cs"));
        Assert.Contains("CaptionRules.ArrowFor", fb); Assert.Contains("Accessibility.CaptionSize", fb);
    }

    // ------------------------------------------------------------------ AX-10 rebinding (the source rules; the Game's --check-keymap and self test run the engine side)

    static readonly Regex Def = new(@"A\((\w+), ""(\w+)""((?:, (?:K|M|Binding\.P)\([^)]*\))+)\);", RegexOptions.Compiled);

    [Fact]
    public void AX10_EveryActionIsRebindableAndNamed_AndTheFightReadsAttackAndBlockAsActions()
    {
        string game = Path.Combine(TalkKit.Root(), "src", "Ravensguard.Game");
        var defs = File.ReadAllText(Path.Combine(game, "Input", "InputDefs.cs"));
        var en = TalkKit.EnCsv();
        var ctx = new Dictionary<string, string> { ["G"] = "global", ["W"] = "world", ["C"] = "combatstance", ["S"] = "calledshot", ["B"] = "build", ["U"] = "menu", ["E"] = "blueprinteditor", ["T"] = "trade", ["R"] = "mounted", ["H"] = "choice", ["V"] = "vehicledesigner", ["Lg"] = "ledger", ["Tr"] = "treatment", ["Fc"] = "faction", ["Ta"] = "tactical", ["Ow"] = "orderwheel", ["Ar"] = "armoury" };
        int n = 0;
        foreach (Match m in Def.Matches(defs))
        {
            if (!ctx.TryGetValue(m.Groups[1].Value, out var c)) continue;
            n++;
            string key = "ACTION_" + (c + "_" + m.Groups[2].Value).ToUpperInvariant();
            Assert.True(en.ContainsKey(key), key + " is not named in en.csv, so the settings screen cannot list it");
        }
        Assert.True(n > 250, $"{n} actions parsed");
        // the settings screen lists every action of the table by its context, with the conflict warnings, and the overlay reads the live map
        var screen = File.ReadAllText(Path.Combine(game, "UI", "SettingsScreen.cs"));
        Assert.Contains("foreach (var a in _map.Actions)", screen); Assert.Contains("FindClashes", screen); Assert.Contains("CONTROLS_REJECTED", screen);
        Assert.Contains("InputBootstrap.Map", File.ReadAllText(Path.Combine(game, "UI", "ControlsOverlay.cs")));
        // attack and block were hard coded to the mouse buttons: now they are the actions the player can rebind
        var fight = File.ReadAllText(Path.Combine(game, "World", "Combat", "FightView.cs"));
        Assert.Contains("combatstance.attack", fight); Assert.Contains("combatstance.block", fight); Assert.DoesNotContain("mb.ButtonIndex == MouseButton.Right", fight);
        // sprint and block go through the hold-or-toggle layer
        Assert.Contains("HoldActions.Polled(\"world.sprint\")", File.ReadAllText(Path.Combine(game, "World", "StreetView.cs")));
        Assert.Contains("HoldActions.Event(e, \"combatstance.block\"", fight);
    }
}

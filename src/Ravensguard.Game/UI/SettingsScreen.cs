using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Access;
using Ravensguard.Sim.Core;

namespace Ravensguard.Game.UI;

/// <summary>What the settings screen may do to the run it was opened from (the pause menu): read the parry assist and change it. Null from the main menu, where there is no run.</summary>
public sealed record RunAssist(System.Func<int> ParryPm, System.Func<bool> Ironman, System.Func<int, bool> TrySetParry);

/// <summary>
/// The settings screen (accessibility-and-settings 3.1): Display, Text, Motion, Audio, Controls, Assists, Watch, Hints and Privacy. A change applies at once and is saved to the profile's settings file; the window mode and size wait for
/// Apply and revert after 15 s unless kept. Rebinding, with conflict warnings, is the Controls tab. Keyboard and mouse only (D5).
/// </summary>
public partial class SettingsScreen : Control
{
    readonly ScreenRouter _router;
    readonly RunAssist? _run;
    readonly KeyMap _map = InputBootstrap.Map;
    readonly Dictionary<string, Button> _buttons = new();
    Label _warn = null!;
    /// <summary>The tabs, for the smoke and layout checks.</summary>
    public TabContainer Tabs { get; private set; } = null!;
    InputAction? _capturing;
    Key _pendingModifier = Key.None;

    public SettingsScreen(ScreenRouter router, RunAssist? run = null) { _router = router; _run = run; }

    PlayerSettings D => Settings.Data;
    void Commit() => Settings.Commit(GetWindow());

    public override void _Ready()
    {
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var s in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + s, 48);
        AddChild(margin);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        margin.AddChild(v);
        v.AddChild(new Label { Text = L.T("SETTINGS_TITLE"), ThemeTypeVariation = "TitleLabel" });

        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill, TabsVisible = true };
        v.AddChild(tabs);
        foreach (var (key, build) in new (string, System.Func<Control>)[]
        {
            ("SETTINGS_TAB_DISPLAY", BuildDisplayTab), ("ax_tab_text", BuildTextTab), ("ax_tab_motion", BuildMotionTab), ("ax_tab_audio", BuildAudioTab),
            ("SETTINGS_TAB_CONTROLS", BuildControlsTab), ("ax_tab_assists", BuildAssistsTab), ("ax_tab_watch", BuildWatchTab), ("ax_tab_hints", BuildHintsTab), ("SETTINGS_TAB_PRIVACY", BuildPrivacyTab), ("ach_ui_title", AchievementsTab.Build),
        })
        {
            var tab = build();
            tab.Name = L.T(key);
            tabs.AddChild(tab);
        }
        Tabs = tabs;

        var back = ScreenRouter.HintButton(L.T("UI_BACK"), "menu.back");
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        back.Pressed += _router.Pop;
        v.AddChild(back);
    }

    Control BuildControlsTab()
    {
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        var top = new HBoxContainer();
        root.AddChild(top);
        _warn = new Label { ThemeTypeVariation = "WarnLabel", SizeFlagsHorizontal = SizeFlags.ExpandFill, Text = L.T("CONTROLS_HELP"), AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) };
        top.AddChild(_warn);
        var reset = new Button { Text = L.T("CONTROLS_RESET_ALL") };
        reset.Pressed += () => { _map.ResetAll(); Persist(); RefreshAll(); _warn.Text = L.T("CONTROLS_RESET_DONE"); };
        top.AddChild(reset);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        root.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);

        // hold or toggle and the mouse (accessibility 3.1, AX-5)
        list.AddChild(new Label { Text = L.T("ax_controls_feel"), ThemeTypeVariation = "GoldLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) });
        var holdItems = new[] { L.T("ax_hold"), L.T("ax_toggle") };
        list.AddChild(Option("ax_sprint_mode", holdItems, (int)D.Sprint, i => { D.Sprint = (HoldMode)i; HoldActions.ResetAll(); Commit(); }));
        list.AddChild(Option("ax_block_mode", holdItems, (int)D.Block, i => { D.Block = (HoldMode)i; HoldActions.ResetAll(); Commit(); }));
        list.AddChild(Option("ax_wheel_mode", holdItems, (int)D.OrderWheel, i => { D.OrderWheel = (HoldMode)i; Commit(); }));
        list.AddChild(Slider("ax_mouse_sens", D.MouseSensitivity, 50, 200, 10, v => { D.MouseSensitivity = v; Commit(); }, v => v + "%"));
        list.AddChild(UiKit.Hint(L.T("ax_mouse_sens_tip"), true));

        InputContext? last = null;
        foreach (var a in _map.Actions)
        {
            if (a.Context != last)
            {
                last = a.Context;
                list.AddChild(new Label { Text = L.T("CONTEXT_" + a.Context.ToString().ToUpperInvariant()), ThemeTypeVariation = "GoldLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) });
            }
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = L.T(a.LocKey), SizeFlagsHorizontal = SizeFlags.ExpandFill });
            var b = new Button { CustomMinimumSize = new Vector2(240, 0) };
            var action = a;
            b.Pressed += () => BeginCapture(action);
            row.AddChild(b);
            _buttons[a.Id] = b;
            list.AddChild(row);
        }
        RefreshAll();
        return root;
    }

    string Describe(InputAction a)
    {
        var l = _map.Get(a.Id);
        return l.Count == 0 ? L.T("CONTROLS_UNBOUND") : string.Join(" / ", l.Select(b => b.Describe()));
    }

    void RefreshAll()
    {
        foreach (var a in _map.Actions) _buttons[a.Id].Text = Describe(a);
    }

    /// <summary>Saves and registers <paramref name="candidate"/> only if it has no conflicts; otherwise leaves everything untouched.</summary>
    bool TryCommit(KeyMap candidate)
    {
        if (candidate.FindConflicts().Count > 0) return false;
        foreach (var a in _map.Actions) _map.Set(a.Id, candidate.Get(a.Id));
        InputBootstrap.Save(_map);
        InputBootstrap.Register(_map); // also refreshes HintButton labels
        return true;
    }

    void Persist()
    {
        InputBootstrap.Save(_map);
        InputBootstrap.Register(_map);
    }

    void BeginCapture(InputAction a)
    {
        if (_capturing != null) _buttons[_capturing.Id].Text = Describe(_capturing);
        _capturing = a;
        _pendingModifier = Key.None;
        _buttons[a.Id].Text = L.T("CONTROLS_PRESS_KEY");
        _warn.Text = L.T("CONTROLS_CANCEL_HINT");
    }

    static bool IsModifier(Key k) => k is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta;

    static bool IsLetter(Key k) => k is >= Key.A and <= Key.Z;

    /// <summary>Only actions whose default is a lone modifier (sprint = Shift, nameplates = Alt) may be bound to one.</summary>
    static bool AllowsLoneModifier(InputAction a) => a.Defaults.Any(d => d.IsKeyboard && IsModifier((Key)d.Code));

    bool IsOverButton() => GetViewport().GuiGetHoveredControl() is BaseButton;

    public override void _Input(InputEvent e)
    {
        if (_capturing == null) return;
        Binding? nb = null;
        if (e is InputEventKey k)
        {
            if (k.Echo) return;
            if (k.Pressed)
            {
                if (k.Keycode == Key.Escape) { EndCapture(); GetViewport().SetInputAsHandled(); return; } // Esc is never bindable
                if (IsModifier(k.Keycode)) { _pendingModifier = k.Keycode; GetViewport().SetInputAsHandled(); return; }
                var m = (k.ShiftPressed ? Mods.Shift : 0) | (k.CtrlPressed ? Mods.Ctrl : 0) | (k.AltPressed ? Mods.Alt : 0);
                // Letters bind by physical position so WASD-style layouts survive AZERTY/QWERTZ.
                var phys = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                nb = IsLetter(k.Keycode) || IsLetter(phys) ? Binding.P(IsLetter(phys) ? phys : k.Keycode, m) : Binding.K(k.Keycode, m);
            }
            else if (_pendingModifier == k.Keycode && _pendingModifier != Key.None)
            {
                // A modifier pressed and released alone is only meaningful for hold-modifier actions; Meta never.
                var mod = _pendingModifier;
                _pendingModifier = Key.None;
                if (mod == Key.Meta || !AllowsLoneModifier(_capturing)) { GetViewport().SetInputAsHandled(); return; }
                nb = Binding.K(mod);
            }
            else return;
        }
        else if (e is InputEventMouseButton mb && mb.Pressed)
        {
            // Clicks on buttons (other actions, Reset, Back) are UI, not bindings. Plain left-click elsewhere may be bound.
            if (mb.ButtonIndex == MouseButton.Left && IsOverButton()) return;
            if (IsOverButton() && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) return;
            var m = (mb.ShiftPressed ? Mods.Shift : 0) | (mb.CtrlPressed ? Mods.Ctrl : 0) | (mb.AltPressed ? Mods.Alt : 0);
            nb = Binding.M(mb.ButtonIndex, m);
        }
        if (nb is not { } binding) return;
        GetViewport().SetInputAsHandled();

        var action = _capturing;
        EndCapture();
        Apply(action, binding);
    }

    /// <summary>Applies a captured binding. Exact clashes offer a swap; shadowing clashes are rejected. A conflicting map is never persisted.</summary>
    void Apply(InputAction action, Binding binding)
    {
        var clashes = _map.FindClashes(action, binding);
        if (clashes.Count == 0)
        {
            var cand = _map.Clone();
            cand.Rebind(action.Id, binding);
            if (!TryCommit(cand)) { _warn.Text = L.F("CONTROLS_REJECTED", binding.Describe(), "?"); return; }
            RefreshAll();
            return;
        }

        var names = string.Join(", ", clashes.Select(c => L.T(c.LocKey)));
        bool swappable = clashes.All(c => _map.Get(c.Id).Contains(binding));
        if (!swappable)
        {
            _warn.Text = L.F("CONTROLS_REJECTED", binding.Describe(), names);
            return;
        }
        _router.ShowModal(L.T("CONTROLS_SWAP_TITLE"), L.F("CONTROLS_SWAP_BODY", binding.Describe(), names),
            (L.T("CONTROLS_SWAP"), () => Swap(action, binding, clashes)),
            (L.T("CONTROLS_KEEP"), () => _warn.Text = L.T("CONTROLS_HELP")));
    }

    void Swap(InputAction action, Binding binding, List<InputAction> clashes)
    {
        var cand = _map.Clone();
        var old = cand.Get(action.Id).FirstOrDefault(b => b.IsKeyboard == binding.IsKeyboard);
        bool hadOld = cand.Get(action.Id).Any(b => b.IsKeyboard == binding.IsKeyboard);
        cand.Rebind(action.Id, binding);
        foreach (var c in clashes)
        {
            cand.Unbind(c.Id, binding);
            if (hadOld) cand.Rebind(c.Id, old); // the clashing action takes over the key this one gave up
        }
        if (TryCommit(cand)) { RefreshAll(); _warn.Text = L.T("CONTROLS_HELP"); }
        else _warn.Text = L.F("CONTROLS_REJECTED", binding.Describe(), string.Join(", ", clashes.Select(c => L.T(c.LocKey))));
    }

    void EndCapture()
    {
        _capturing = null;
        _warn.Text = L.T("CONTROLS_HELP");
        RefreshAll();
    }

    // ------------------------------------------------------------------ row builders

    static VBoxContainer Column() { var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 10); return v; }

    /// <summary>A tab's column inside a scroll: with the text at its largest a tab is taller than 540 pixels, so every tab scrolls rather than clips.</summary>
    static Control Scrolled(VBoxContainer v)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(v);
        return scroll;
    }

    static HBoxContainer Option(string labelKey, string[] items, int selected, System.Action<int> set, string? tipKey = null, OptionButton? into = null)
    {
        var row = new HBoxContainer();
        var lab = new Label { Text = L.T(labelKey), SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        row.AddChild(lab);
        var opt = into ?? new OptionButton();
        foreach (var it in items) opt.AddItem(it);
        opt.Selected = Mathf.Clamp(selected, 0, items.Length - 1);
        opt.ItemSelected += i => set((int)i);
        if (tipKey != null) { lab.TooltipText = L.T(tipKey); opt.TooltipText = L.T(tipKey); }
        row.AddChild(opt);
        return row;
    }

    static HBoxContainer Slider(string labelKey, int value, int min, int max, int step, System.Action<int> set, System.Func<int, string> fmt)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = L.T(labelKey), SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var val = new Label { Text = fmt(value), CustomMinimumSize = new Vector2(64, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var sl = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(200, 24), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        sl.ValueChanged += v => { val.Text = fmt((int)v); set((int)v); };
        row.AddChild(sl); row.AddChild(val);
        return row;
    }

    static string[] Steps(params string[] keys) => System.Array.ConvertAll(keys, L.T);

    // ------------------------------------------------------------------ Display

    static readonly (int W, int H)[] Sizes = [(0, 0), (960, 540), (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1080), (2560, 1440), (3440, 1440), (3840, 2160)];
    OptionButton _modeOpt = null!, _sizeOpt = null!;
    Control _revertBox = null!;
    Label _revertLabel = null!;
    double _revertLeft;
    (WindowMode Mode, int W, int H) _revertTo;

    Control BuildDisplayTab()
    {
        var v = Column();
        _modeOpt = new OptionButton();
        v.AddChild(Option("ax_window_mode", Steps("ax_mode_windowed", "ax_mode_fullscreen", "ax_mode_borderless"), (int)D.WindowMode, i => D.WindowMode = (WindowMode)i, "ax_window_tip", _modeOpt));
        _sizeOpt = new OptionButton();
        int sel = System.Array.FindIndex(Sizes, z => z.W == D.ResolutionW && z.H == D.ResolutionH);
        v.AddChild(Option("ax_resolution", System.Array.ConvertAll(Sizes, z => z.W == 0 ? L.T("ax_res_keep") : $"{z.W} x {z.H}"), sel < 0 ? 0 : sel, i => { D.ResolutionW = Sizes[i].W; D.ResolutionH = Sizes[i].H; }, "ax_resolution_tip", _sizeOpt));
        var apply = new Button { Text = L.T("ax_apply_window"), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        apply.Pressed += ApplyWindowWithRevert;
        v.AddChild(apply);
        var rbox = new HBoxContainer { Visible = false }; rbox.AddThemeConstantOverride("separation", 10);
        _revertLabel = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, ThemeTypeVariation = "WarnLabel" };
        var keep = new Button { Text = L.T("ax_keep") }; keep.Pressed += () => EndRevert(true);
        var undo = new Button { Text = L.T("ax_revert") }; undo.Pressed += () => EndRevert(false);
        rbox.AddChild(_revertLabel); rbox.AddChild(keep); rbox.AddChild(undo);
        _revertBox = rbox; v.AddChild(rbox);

        var scale = new OptionButton();
        v.AddChild(Option("DISPLAY_UI_SCALE", [L.T("DISPLAY_SCALE_AUTO"), "1x", "2x", "3x"], D.UiScale, i => { D.UiScale = i; Commit(); }, "ax_scale_tip", scale));
        v.AddChild(Toggle("ax_smooth", D.SmoothScaling, on => D.SmoothScaling = on));
        v.AddChild(UiKit.Hint(L.T("ax_smooth_tip"), true));
        v.AddChild(Option("ax_frame_cap", System.Array.ConvertAll(PlayerSettings.FrameCaps, c => c == 0 ? L.T("ax_no_cap") : c + ""), System.Array.IndexOf(PlayerSettings.FrameCaps, D.FrameCap), i => { D.FrameCap = PlayerSettings.FrameCaps[i]; Commit(); }));
        v.AddChild(Toggle("ax_vsync", D.VSync, on => D.VSync = on));
        return Scrolled(v);
    }

    /// <summary>Applies the window mode and size, then asks to keep them: unless kept inside 15 seconds the window goes back (a mode or size the screen cannot show must never strand the player).</summary>
    void ApplyWindowWithRevert()
    {
        var win = GetWindow();
        _revertTo = Settings.WindowNow(win);
        Settings.ApplyWindow(win);
        _revertLeft = 15;
        _revertBox.Visible = true;
        UpdateRevertText();
    }

    void UpdateRevertText() => _revertLabel.Text = L.F("ax_revert_in", (int)System.Math.Ceiling(_revertLeft));

    void EndRevert(bool keep)
    {
        _revertBox.Visible = false; _revertLeft = 0;
        if (keep) { Commit(); return; }
        D.WindowMode = _revertTo.Mode;
        D.ResolutionW = _revertTo.Mode == WindowMode.Windowed ? _revertTo.W : 0; D.ResolutionH = _revertTo.Mode == WindowMode.Windowed ? _revertTo.H : 0;
        Settings.ApplyWindow(GetWindow());
        _modeOpt.Selected = (int)D.WindowMode;
        int i = System.Array.FindIndex(Sizes, z => z.W == D.ResolutionW && z.H == D.ResolutionH);
        _sizeOpt.Selected = i < 0 ? 0 : i;
        Commit();
    }

    public override void _Process(double delta)
    {
        if (_revertLeft <= 0) return;
        _revertLeft -= delta;
        if (_revertLeft <= 0) EndRevert(false); else UpdateRevertText();
    }

    // ------------------------------------------------------------------ Text, Motion, Audio

    Control BuildTextTab()
    {
        var v = Column();
        v.AddChild(Option("ax_text_size", Steps("ax_text_normal", "ax_text_large", "ax_text_largest"), D.TextSize, i => { D.TextSize = i; Commit(); }, "ax_text_size_tip"));
        v.AddChild(UiKit.Hint(L.T("ax_text_sample"), true));
        v.AddChild(Toggle("ax_nameplates", D.NameplatesAlways, on => D.NameplatesAlways = on));
        v.AddChild(Option("ax_log_spacing", Steps("ax_spacing_normal", "ax_spacing_wide", "ax_spacing_wider"), D.LogLineSpacing, i => { D.LogLineSpacing = i; Commit(); }));
        v.AddChild(Option("fl_set_logsize", ["1x", "2x", "3x"], D.LogTextSize - 1, i => { D.LogTextSize = i + 1; Commit(); }));
        v.AddChild(UiKit.Hint(L.T("fl_set_icons"), true));
        // the colour key: each state colour with the icon that always goes with it (accessibility 3.3)
        v.AddChild(new Label { Text = L.T("ax_state_key"), ThemeTypeVariation = "GoldLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) });
        var key = new HFlowContainer(); key.AddThemeConstantOverride("h_separation", 18); key.AddThemeConstantOverride("v_separation", 6);
        foreach (var st in FactionPalette.States)
        {
            var item = new HBoxContainer(); item.AddThemeConstantOverride("separation", 6);
            var col = new Color(((st.Rgb >> 16) & 255) / 255f, ((st.Rgb >> 8) & 255) / 255f, (st.Rgb & 255) / 255f);
            item.AddChild(new TextureRect { Texture = PixelIcons.State(st.Icon, col), StretchMode = TextureRect.StretchModeEnum.Keep, CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter });
            var lab = new Label { Text = L.T("ax_state_" + st.Id) }; lab.AddThemeColorOverride("font_color", col);
            item.AddChild(lab); key.AddChild(item);
        }
        v.AddChild(key);
        return Scrolled(v);
    }

    Control BuildMotionTab()
    {
        var v = Column();
        // shake, flashes and slow motion off give none of them (feedback-flavour-log 4.7); all three apply at once
        v.AddChild(Option("DISPLAY_SCREEN_SHAKE", Steps("ax_on", "ax_low", "ax_off"), (int)D.Shake, i => { D.Shake = (ShakeLevel)i; Commit(); }, "fl_set_shake_tip"));
        var flash = Toggle("DISPLAY_FLASHES", D.Flashes, on => D.Flashes = on); flash.TooltipText = L.T("fl_set_flash_tip"); v.AddChild(flash);
        var slow = Toggle("DISPLAY_SLOW_MOTION", D.SlowMotion, on => D.SlowMotion = on); slow.TooltipText = L.T("fl_set_slow_tip"); v.AddChild(slow);
        v.AddChild(UiKit.Hint(L.T("fl_set_slow_tip"), true));
        v.AddChild(Toggle("fl_set_reduce_blood", D.ReduceBlood, on => D.ReduceBlood = on));
        v.AddChild(Option("ax_camera_follow", Steps("ax_cam_slow", "ax_cam_normal", "ax_cam_fast"), D.CameraFollow - 1, i => { D.CameraFollow = i + 1; Commit(); }, "ax_camera_follow_tip"));
        return Scrolled(v);
    }

    Control BuildAudioTab()
    {
        var v = Column();
        foreach (var (bus, key) in new[] { (Audio.MixBus.Master, "ax_vol_master"), (Audio.MixBus.Music, "ax_vol_music"), (Audio.MixBus.Ambience, "ax_vol_ambience"), (Audio.MixBus.Effects, "ax_vol_effects"), (Audio.MixBus.Interface, "ax_vol_interface") })
        {
            var b = bus;
            v.AddChild(Slider(key, Audio.AudioMix.Volume(b), 0, 100, 5, n => { Audio.AudioMix.SetVolume(b, n); Commit(); }, n => n + "%"));
            v.AddChild(Toggle(key.Replace("ax_vol_", "ax_mute_"), Audio.AudioMix.Muted(b), on => Audio.AudioMix.SetMuted(b, on)));
        }
        v.AddChild(Toggle("ax_mono", D.Mono, on => D.Mono = on));
        v.AddChild(Option("ax_captions", Steps("ax_cap_off", "ax_cap_important", "ax_cap_all"), (int)D.Captions, i => { D.Captions = (CaptionMode)i; Commit(); }, "ax_captions_tip"));
        v.AddChild(Option("ax_caption_size", ["1x", "2x", "3x"], D.CaptionSize - 1, i => { D.CaptionSize = i + 1; Commit(); }));
        v.AddChild(UiKit.Hint(L.T("ax_captions_tip"), true));
        return Scrolled(v);
    }

    // ------------------------------------------------------------------ Assists, Watch, Hints

    Control BuildAssistsTab()
    {
        var v = Column();
        v.AddChild(UiKit.Hint(L.T("ax_assist_help"), true));
        var parryItems = Steps("ax_parry_1000", "ax_parry_1500", "ax_parry_2000");
        int cur = _run == null ? 0 : System.Math.Max(0, System.Array.IndexOf(Difficulty.ParryAssistChoices, _run.ParryPm()));
        var parryOpt = new OptionButton();
        v.AddChild(Option("ax_parry", parryItems, cur, i =>
        {
            if (_run == null || _run.TrySetParry(Difficulty.ParryAssistChoices[i])) return;
            parryOpt.Selected = System.Math.Max(0, System.Array.IndexOf(Difficulty.ParryAssistChoices, _run.ParryPm()));
            _router.ShowToast(L.T("ax_parry_refused"));
        }, "ax_parry_tip", parryOpt));
        bool ironman = _run?.Ironman() ?? false;
        parryOpt.Disabled = _run == null || ironman;
        v.AddChild(UiKit.Hint(L.T(_run == null ? "ax_parry_norun" : ironman ? "ax_parry_ironman" : "ax_parry_help"), true));
        v.AddChild(Toggle("ax_pause_any", D.PauseOnAnyInterrupt, on => D.PauseOnAnyInterrupt = on));
        v.AddChild(Option("ax_speed_cap", System.Array.ConvertAll(PlayerSettings.SpeedCaps, c => c == 0 ? L.T("ax_no_cap") : c + "x"), System.Array.IndexOf(PlayerSettings.SpeedCaps, D.SpeedCap), i => { D.SpeedCap = PlayerSettings.SpeedCaps[i]; Commit(); }, "ax_speed_cap_tip"));
        return Scrolled(v);
    }

    Control BuildWatchTab()
    {
        var v = Column();
        v.AddChild(UiKit.Hint(L.T("ax_watch_help"), true));
        v.AddChild(Toggle("ax_watch_takeback", D.WatchTakeBack, on => D.WatchTakeBack = on));
        v.AddChild(Option("ax_watch_cap", System.Array.ConvertAll(PlayerSettings.WatchCaps, c => c + "x"), System.Array.IndexOf(PlayerSettings.WatchCaps, D.WatchSpeedCap), i => { D.WatchSpeedCap = PlayerSettings.WatchCaps[i]; Commit(); }));
        v.AddChild(new Label { Text = L.T("ax_watch_pauses"), ThemeTypeVariation = "GoldLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) });
        foreach (var (bit, key) in new[] { (WatchKinds.Danger, "ax_watch_danger"), (WatchKinds.Over, "ax_watch_over"), (WatchKinds.Losing, "ax_watch_losing"), (WatchKinds.AmmoOut, "ax_watch_ammo") })
        {
            int b = bit;
            v.AddChild(Toggle(key, (D.WatchPauseMask & b) != 0, on => D.WatchPauseMask = on ? D.WatchPauseMask | b : D.WatchPauseMask & ~b));
        }
        return Scrolled(v);
    }

    Control BuildHintsTab()
    {
        var v = Column();
        // contextual hints (onboarding spec 3.1, 6): off, minimal or full, auto by default (full for the first hour of the first character); the "seen" marks live in the profile and can be reset
        var hrow = new HBoxContainer();
        hrow.AddChild(new Label { Text = L.T("SETTINGS_HINTS"), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var hopt = new OptionButton();
        foreach (var k in new[] { "SETTINGS_HINTS_AUTO", "SETTINGS_HINTS_OFF", "SETTINGS_HINTS_MIN", "SETTINGS_HINTS_FULL" }) hopt.AddItem(L.T(k));
        hopt.Selected = (int)Settings.Hints.Setting;
        hopt.ItemSelected += i => { Settings.Hints.Setting = (Ravensguard.Sim.Onboarding.HintSetting)i; Settings.Save(); };
        hrow.AddChild(hopt);
        v.AddChild(hrow);
        var hreset = new Button { Text = L.T("SETTINGS_HINTS_RESET"), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        hreset.Pressed += () => { Settings.Hints.ResetSeen(); Settings.Save(); _router.ShowToast(L.T("SETTINGS_HINTS_RESET_DONE")); };
        v.AddChild(hreset);
        return Scrolled(v);
    }

    /// <summary>Privacy (testers spec 6): consent for bug-report files (off until agreed; nothing is ever sent), the log level and where the local files are.</summary>
    Control BuildPrivacyTab()
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        var status = new Label { ThemeTypeVariation = "HintLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var consent = new CheckBox { Text = L.T("PRIVACY_CONSENT"), ButtonPressed = Diagnostics.GameDiagnostics.Consent.IsGranted, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) };
        consent.Toggled += on =>
        {
            if (on) Diagnostics.GameDiagnostics.Consent.Accept(); else Diagnostics.GameDiagnostics.Consent.Withdraw(deleteReports: false);
            Diagnostics.GameDiagnostics.Info("report", "consent " + (on ? "given" : "withdrawn"));
        };
        v.AddChild(consent);
        var debug = new CheckBox { Text = L.T("PRIVACY_DEBUG"), ButtonPressed = Diagnostics.GameDiagnostics.Log?.MinLevel == Ravensguard.Sim.Diagnostics.LogLevel.Debug, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) };
        debug.Toggled += on => { if (Diagnostics.GameDiagnostics.Log is { } log) log.MinLevel = on ? Ravensguard.Sim.Diagnostics.LogLevel.Debug : Ravensguard.Sim.Diagnostics.LogLevel.Info; };
        v.AddChild(debug);
        // P8-RL-1 (D9 (c)): crash reports are sent only when an address is set and this is on; asked once, changeable here
        var send = new CheckBox { Text = L.T("cru_setting"), ButtonPressed = Diagnostics.CrashUploadService.Choice.Current == Ravensguard.Sim.Diagnostics.UploadChoice.Always, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0), Disabled = Diagnostics.CrashUploadService.Endpoint == null };
        send.Toggled += on => Diagnostics.CrashUploadService.SetAlways(on);
        v.AddChild(send);
        v.AddChild(Diagnostics.CrashUploadService.Endpoint == null ? NewGame.UiKit.Hint(L.T("cru_setting_none"), true) : NewGame.UiKit.Hint(L.T("cru_setting_note"), true));
        var logs = new Button { Text = L.T("PRIVACY_LOGS"), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        logs.Pressed += () => OS.ShellOpen(ProjectSettings.GlobalizePath("user://logs"));
        v.AddChild(logs);
        var reports = new Button { Text = L.T("PRIVACY_REPORTS"), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        reports.Pressed += () => { var d = ProjectSettings.GlobalizePath("user://reports"); System.IO.Directory.CreateDirectory(d); OS.ShellOpen(d); };
        v.AddChild(reports);
        var del = new Button { Text = L.T("PRIVACY_DELETE"), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        del.Pressed += () => { Diagnostics.GameDiagnostics.Consent.Withdraw(); consent.SetPressedNoSignal(false); if (Diagnostics.CrashUploadService.Choice.Current == Ravensguard.Sim.Diagnostics.UploadChoice.Always) { Diagnostics.CrashUploadService.Choice.Set(Ravensguard.Sim.Diagnostics.UploadChoice.Never); send.SetPressedNoSignal(false); } status.Text = L.T("PRIVACY_DELETED"); };
        v.AddChild(del);
        v.AddChild(status);
        return Scrolled(v);
    }

    CheckBox Toggle(string key, bool value, System.Action<bool> set)
    {
        var c = new CheckBox { Text = L.T(key), ButtonPressed = value, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(160, 0) };
        c.Toggled += on => { set(on); Commit(); };
        return c;
    }
}

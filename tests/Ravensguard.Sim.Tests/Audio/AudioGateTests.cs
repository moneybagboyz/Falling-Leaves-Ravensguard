using Ravensguard.Content;
using Voice = Ravensguard.Game.Audio.Engine.Voice;
using Ravensguard.Game.Audio.Engine;
using Ravensguard.Sim.Combat.Flavour;
using Ravensguard.Sim.Dialogue;
using Ravensguard.Sim.Tests.Combat.Flavour;

namespace Ravensguard.Sim.Tests.Audio;

/// <summary>Phase 8 P8-AU-1 gates AU-1 to AU-6 (audio spec 5) on the engine compiled from <c>src/Ravensguard.Game/Audio/Engine</c>, with a recording backend in place of Godot.</summary>
public class AudioGateTests(FlavourFixture fx) : IClassFixture<FlavourFixture>
{
    sealed class Rec : IAudioBackend
    {
        public List<(Voice V, string File)> Started = [];
        public List<int> Stopped = [];
        public Dictionary<string, float> Loops = new();
        public void PlayVoice(Voice voice, string file) => Started.Add((voice, file));
        public void StopVoice(int handle) => Stopped.Add(handle);
        public void SetLoop(string channel, string id, string file, float gain, Bus bus) => Loops[channel] = gain;
    }

    AudioEngine Engine(Rec rec, Func<int, int, int>? rand = null)
        => new(rec, fx.Audio, fx.F.Db.All<AmbienceDef>(), fx.F.Db.All<MusicDef>(), rand ?? ((a, _) => a));

    static AudioFrame Frame(Listener? l = null, IReadOnlyList<Combatant>? f = null, bool hostile = false, bool contact = false)
        => new() { Listener = l ?? new Listener(0, 0, 0), Fighters = f ?? [], HostileNear = hostile, Contact = contact };

    // ---------------------------------------------------------------- AU-1

    [Fact]
    public void AU1_SixtySoundsAtOnce_TheFortyEightOfHighestPriorityPlay()
    {
        var bank = new VoiceBank();
        var prios = Enumerable.Range(0, 60).Select(i => (i * 7) % 23 + 1).ToList();
        for (int i = 0; i < 60; i++) bank.Request("s" + i, prios[i], Bus.Effects, 0, 1000, 1f, 0f, 0, out _);
        Assert.Equal(48, bank.Active.Count);
        var kept = bank.Active.Select(v => v.Priority).OrderDescending().ToList();
        Assert.Equal(prios.OrderDescending().Take(48), kept);
        // through the engine too: 60 blows of a mix of rows, all in range
        var rec = new Rec();
        var e = Engine(rec);
        var rows = fx.Audio.Where(a => !a.Silent).OrderBy(a => a.Id, StringComparer.Ordinal).ToList();
        for (int i = 0; i < 60; i++) e.Play(rows[i % rows.Count].Id, 1000 + i * 100, 0, 1000);
        Assert.Equal(48, e.Voices.Active.Count);
        int lowestKept = e.Voices.Active.Min(v => v.Priority);
        Assert.All(rec.Started.Where(s => !e.Voices.Active.Contains(s.V)), s => Assert.True(s.V.Priority <= lowestKept));
        // a voice ends and its place is free again
        Assert.Equal(48, e.Voices.Active.Count);
        e.Update(2000, Frame());
        Assert.Empty(e.Voices.Active);
    }

    [Fact]
    public void AU1_ANewSoundOfEqualPriorityDoesNotTakeAVoice()
    {
        var bank = new VoiceBank();
        for (int i = 0; i < 48; i++) bank.Request("a", 10, Bus.Effects, 0, 1000, 1f, 0f, 0, out _);
        Assert.Null(bank.Request("b", 10, Bus.Effects, 0, 1000, 1f, 0f, 0, out int s1)); Assert.Equal(0, s1);
        Assert.NotNull(bank.Request("c", 11, Bus.Effects, 0, 1000, 1f, 0f, 0, out int s2)); Assert.NotEqual(0, s2);
    }

    // ---------------------------------------------------------------- AU-2

    [Fact]
    public void AU2_FallOff_OneHalfOneEleventhAndSilentBeyondFortyMetres()
    {
        Assert.Equal(1f, AudioMath.Falloff(0), 5);
        Assert.Equal(0.5f, AudioMath.Falloff(4), 5);
        Assert.Equal(1f / 11f, AudioMath.Falloff(40), 5);
        Assert.Equal(0f, AudioMath.Falloff(41));
        var rec = new Rec();
        var e = Engine(rec);
        foreach (var (m, want) in new[] { (0, 1f), (4, 0.5f), (40, 1f / 11f), (41, 0f) })
        {
            rec.Started.Clear();
            var v = e.Play("combat.death", m * 1000L, 0, 1000);
            if (want == 0f) { Assert.Null(v); Assert.Empty(rec.Started); }
            else Assert.Equal(want, v!.Gain, 4);
        }
        // panning follows the screen x: right of the listener pans right, left pans left
        e.Update(0, new AudioFrame { Listener = new Listener(0, 0, 0), ScreenWidth = 960, PxPerM = 24 });
        Assert.True(e.Play("combat.death", 10_000, 0, 1000)!.Pan > 0.2f);
        Assert.True(e.Play("combat.death", -10_000, 0, 1000)!.Pan < -0.2f);
        Assert.Equal(0f, e.Play("combat.death", 0, 0, 1000)!.Pan, 3);
    }

    [Fact]
    public void AU2_TheListenerIsTheCameraAtCloseAndStreetAndTheHeroAtFieldAndCommand()
    {
        var cam = new Listener(1000, 0, 0); var hero = new Listener(9000, 0, 0);
        Assert.Equal(cam, Listener.Pick(ZoomBand.Close, cam, hero));
        Assert.Equal(cam, Listener.Pick(ZoomBand.Street, cam, hero));
        Assert.Equal(hero, Listener.Pick(ZoomBand.Field, cam, hero));
        Assert.Equal(hero, Listener.Pick(ZoomBand.Command, cam, hero));
    }

    // ---------------------------------------------------------------- AU-3

    [Fact]
    public void AU3_Occlusion_TwoWallsAndALevelCostTwentyFourDb()
    {
        Assert.Equal(-24f, AudioMath.OcclusionDb(2, 1));
        Assert.Equal(-18f, AudioMath.OcclusionDb(5, 0)); // walls count up to 3
        // a real wall line between the sound and the listener, read by the grid probe
        var probe = new GridOcclusion((cx, cy, lvl) => cx is 3 or 5);
        Assert.Equal((2, 0), probe.Between(0, 500, 0, 9500, 500, 0));
        Assert.Equal((2, 1), probe.Between(0, 500, 1, 9500, 500, 0));
        Assert.Equal((0, 0), probe.Between(6500, 500, 0, 9500, 500, 0));
        var rec = new Rec();
        var e = Engine(rec);
        var open = e.Play("combat.death", 8500, 500, 1000)!.Gain;
        e.Occlusion = probe;
        var shut = e.Play("combat.death", 8500, 500, 1000)!.Gain;
        Assert.Equal(open * AudioMath.DbToGain(-12f), shut, 4);
    }

    // ---------------------------------------------------------------- AU-4

    [Fact]
    public void AU4_BattleBed_ThirtyMenInContactStopSingleLowBlowsAndStartTheBed_ADeathStillPlays()
    {
        var rec = new Rec();
        var e = Engine(rec);
        var men = Enumerable.Range(0, 30).Select(i => new Combatant(i * 800, 0, true, i % 5 == 0)).ToList();
        e.Update(50, Frame(f: men.Take(20).ToList()));
        Assert.False(e.Bed.Active);
        Assert.NotNull(e.Play("combat.hit.flesh", 2000, 0, 800));
        e.Update(50, Frame(f: men));
        Assert.True(e.Bed.Active);
        Assert.Equal(24, e.Bed.Foot); Assert.Equal(6, e.Bed.Horse);
        Assert.Null(e.Play("combat.hit.flesh", 2000, 0, 800));                 // priority 10
        Assert.Null(e.Play("combat.block", 2000, 0, 800));                     // priority 10
        Assert.NotNull(e.Play("combat.death", 2000, 0, 800));                  // priority 22
        Assert.NotNull(e.Play("combat.bone.break", 2000, 0, 800));             // priority 20
        Assert.NotNull(e.Play("combat.horn", 2000, 0, 800));                   // priority 12 but exempt
        Assert.NotNull(e.Play("combat.hit.flesh", 2000, 0, 800, hero: true));  // the hero's own blow
        Assert.True(rec.Loops["bed:" + BattleBed.Clash] > 0 && rec.Loops["bed:" + BattleBed.Shouts] > 0 && rec.Loops["bed:" + BattleBed.Horses] > 0);
        Assert.True(e.Bed.Level(BattleBed.Clash) > e.Bed.Level(BattleBed.Horses));
        // men out of range (more than 60 m) do not count; the bed lets go 2 s after the count drops
        var far = men.Select(m => m with { XMm = m.XMm + 70_000 }).ToList();
        e.Update(1000, Frame(f: far)); Assert.True(e.Bed.Active);
        e.Update(2100, Frame(f: far)); Assert.False(e.Bed.Active);
        Assert.Equal(0f, rec.Loops["bed:" + BattleBed.Clash]);
        Assert.NotNull(e.Play("combat.hit.flesh", 2000, 0, 800));
    }

    // ---------------------------------------------------------------- AU-5

    [Fact]
    public void AU5_MusicStates_CalmTensionBattleTensionCalm_OnTheStatedTimings()
    {
        var m = new MusicDirector(fx.F.Db.All<MusicDef>(), (a, _) => a);
        double t = 0; var seen = new List<(double At, MusicMood S)>();
        void Run(double to, bool hostile, bool contact)
        {
            while (t < to - 1e-9) { t += 0.1; m.Update(100, hostile, false, contact); if (seen.Count == 0 || seen[^1].S != m.State) seen.Add((Math.Round(t, 1), m.State)); }
        }
        Run(10, false, false);                       // quiet
        Assert.Equal(MusicMood.Calm, m.State); Assert.Empty(m.Levels); // calm is silence first (D4)
        Run(20, true, false);                        // a hostile within 60 m: tension
        Assert.Equal(MusicMood.Tension, m.State);
        Run(30, true, true);                         // the hero's side in contact: battle
        Assert.Equal(MusicMood.Battle, m.State);
        Run(40, true, true);
        Run(45, true, false);                        // contact ends, hostile still near till 45
        Run(59.5, false, false); Assert.Equal(MusicMood.Battle, m.State);
        Run(60.5, false, false);                     // 20 s after the last contact: tension (hostile left at 45.0)
        Assert.Equal(MusicMood.Tension, m.State);
        Run(104.5, false, false); Assert.Equal(MusicMood.Tension, m.State);
        Run(106, false, false);                      // 60 s with no hostile near: calm
        Assert.Equal(MusicMood.Calm, m.State);
        Assert.Equal([MusicMood.Calm, MusicMood.Tension, MusicMood.Battle, MusicMood.Tension, MusicMood.Calm], seen.Select(x => x.S).ToArray());
        Assert.InRange(seen[1].At, 10.0, 10.2); Assert.InRange(seen[2].At, 20.0, 20.2); Assert.InRange(seen[3].At, 59.9, 60.2); Assert.InRange(seen[4].At, 104.9, 105.2);
    }

    [Fact]
    public void AU5_Stems_CrossfadeInFourSecondsAndAChangeWaitsForTheBar_CalmWaitsInSilence()
    {
        var m = new MusicDirector(fx.F.Db.All<MusicDef>(), (a, b) => b - 1);
        var battle = fx.F.Db.All<MusicDef>().First(d => d.State == "battle");
        Assert.InRange(battle.Stems.Count, 2, 4);
        Assert.All(fx.F.Db.All<MusicDef>(), d => Assert.InRange(d.Stems.Count, 2, 4));
        for (int i = 0; i < 10; i++) m.Update(100, false, false, false);  // t = 1.0 s, a bar is 4 s
        Assert.Empty(m.Levels);
        m.Update(100, true, false, true);                                  // battle starts at 1.1 s: stems wait for the bar at 4.0 s
        for (int i = 0; i < 20; i++) m.Update(100, true, false, true);     // 3.1 s
        Assert.Empty(m.Levels);
        for (int i = 0; i < 10; i++) m.Update(100, true, false, true);     // 4.1 s: the bar has come, the fade has begun
        Assert.All(battle.Stems, s => Assert.InRange(m.Levels[s], 0.0f, 0.1f));
        for (int i = 0; i < 40; i++) m.Update(100, true, false, true);     // 4 s later: full
        Assert.All(battle.Stems, s => Assert.Equal(1f, m.Levels[s], 2));
        // calm: after the battle it comes back, enters silent, plays a piece for its length, then waits again (rand returns the longest wait here)
        var calm = fx.F.Db.All<MusicDef>().First(d => d.State == "calm");
        for (int i = 0; i < 3000; i++) m.Update(100, false, false, false); // 300 s with nothing near
        Assert.Equal(MusicMood.Calm, m.State);
        bool played = false; int silentRuns = 0; bool wasSilent = true;
        for (int i = 0; i < 6000; i++)
        {
            m.Update(100, false, false, false);
            if (m.Levels.Any(l => calm.Stems.Contains(l.Key) && l.Value > 0.9f)) played = true;
            if (m.CalmSilent && !wasSilent) silentRuns++;
            wasSilent = m.CalmSilent;
        }
        Assert.True(played, "a calm piece never played");
        Assert.True(silentRuns >= 1, "calm never went back to silence");
    }

    [Fact]
    public void AU5_AmbienceFallsBackToPlaceClearDayAndCrossfadesInThreeSeconds()
    {
        var a = new AmbienceMixer(fx.F.Db.All<AmbienceDef>());
        Assert.Equal("amb.road.clear.day", a.Select("road", "clear", "day")!.Id);
        Assert.Equal("amb.road.rain.day", a.Select("road", "rain", "day")!.Id);
        Assert.Equal("amb.road.clear.day", a.Select("road", "fog", "dusk")!.Id);      // missing cell: place x clear x day
        Assert.All(AmbienceMixer.Places, p => Assert.NotNull(a.Select(p, "snow", "dawn")));
        Assert.Equal("night", AmbienceMixer.HourBand(23)); Assert.Equal("dawn", AmbienceMixer.HourBand(5)); Assert.Equal("dusk", AmbienceMixer.HourBand(19));
        a.Update(0, "road", "clear", "day");
        for (int i = 0; i < 30; i++) a.Update(100, "road", "clear", "day");
        Assert.Equal(1f, a.Levels["amb.road.wind"], 3);
        for (int i = 0; i < 15; i++) a.Update(100, "forest", "clear", "day");        // 1.5 s into the swing: half way
        Assert.Equal(0.5f, a.Levels["amb.road.wind"], 2); Assert.Equal(0.5f, a.Levels["amb.forest.leaves"], 2);
        for (int i = 0; i < 16; i++) a.Update(100, "forest", "clear", "day");
        Assert.False(a.Levels.ContainsKey("amb.road.wind")); Assert.Equal(1f, a.Levels["amb.forest.leaves"], 3);
    }

    [Fact]
    public void BusesVolumeAndMute_ScaleEverythingThatPlays()
    {
        var rec = new Rec();
        var e = Engine(rec);
        var full = e.Play("combat.death", 4000, 0, 1000)!.Gain;
        e.Buses.Set(Bus.Effects, 50, false);
        Assert.Equal(full * 0.5f, e.Play("combat.death", 4000, 0, 1000)!.Gain, 4);
        e.Buses.Set(Bus.Master, 100, true);
        Assert.Null(e.Play("combat.death", 4000, 0, 1000));
    }

    // ---------------------------------------------------------------- AU-6

    [Fact]
    public void AU6_SimUntouched_AFightWithTheAudioEngineListeningHasTheSameHashAsOneWithout()
    {
        var (w1, r1) = fx.Duel(6);
        var rec = new Rec();
        var e = Engine(rec);
        var (w2, r2) = fx.Duel(6);
        foreach (var l in r2.Log.Lines)
        {
            if (AudioMap.Resolve(r2.Log, l, fx.Audio) is { Silent: false } row) e.Play(row.Id, (l.Serial % 30) * 1000L, 0, 700);
            if (l.Serial % 20 == 0) e.Update(50, Frame(f: [new(0, 0, true, false)]));
        }
        Assert.NotEmpty(rec.Started);
        Assert.Equal(w1.Hash(), w2.Hash());
        Assert.Equal(r1.Log.Lines.Count, r2.Log.Lines.Count);
    }

    [Fact]
    public void AU6_TheEngineSourceNeverReachesIntoTheSim()
    {
        string dir = Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "Audio", "Engine");
        foreach (var f in Directory.GetFiles(dir, "*.cs"))
        {
            string src = File.ReadAllText(f);
            Assert.DoesNotContain("using Ravensguard.Sim", src);
            Assert.DoesNotContain("using Godot", src);
            Assert.DoesNotContain("DetRng", src);
            Assert.DoesNotContain("RngStreams", src);
        }
        // the Godot host holds no sim state either: it reads through Feed and writes only to the engine
        string host = File.ReadAllText(Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "Audio", "AudioHost.cs"));
        Assert.DoesNotContain("using Ravensguard.Sim", host);
    }

    // ---------------------------------------------------------------- rows, placeholders, licences (the AU-7 and AU-8 checks, early)

    [Fact]
    public void EveryAmbienceAndMusicRowIsCompleteAndEveryNamedFileExistsOrIsAPlaceholder()
    {
        string root = Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "assets", "audio");
        var amb = fx.F.Db.All<AmbienceDef>().ToList();
        Assert.All(amb, a => { Assert.Contains(a.Place, AmbienceMixer.Places); Assert.Contains(a.Weather, AmbienceMixer.Weathers); Assert.Contains(a.Hour, AmbienceMixer.Hours); Assert.InRange(a.Loops.Count, a.Silent ? 0 : 1, 2); });
        Assert.All(AmbienceMixer.Places, p => Assert.Contains(amb, a => a.Place == p && a.Weather == "clear" && a.Hour == "day"));
        Assert.Equal(amb.Select(a => (a.Place, a.Weather, a.Hour)).Distinct().Count(), amb.Count);
        foreach (var a in amb) foreach (var f in a.Files) Assert.True(File.Exists(Path.Combine(root, f)), f);
        foreach (var s in new[] { "calm", "tension", "battle" }) Assert.Contains(fx.F.Db.All<MusicDef>(), d => d.State == s && d.Culture == "");
        foreach (var d in fx.F.Db.All<MusicDef>()) foreach (var f in d.Files) Assert.True(File.Exists(Path.Combine(root, f)), f);
        foreach (var a in fx.Audio) { Assert.InRange(a.Files.Count, 0, 6); foreach (var f in a.Files) Assert.True(File.Exists(Path.Combine(root, f)), f); }
    }

    [Fact]
    public void PlaceholderTones_AreDeterministicQuietAndLoopsJoinOnWholeCycles()
    {
        var a = PlaceholderTones.OneShot("combat.hit.metal", 1, 300); var b = PlaceholderTones.OneShot("combat.hit.metal", 1, 300);
        Assert.Equal(a, b);
        Assert.NotEqual(a, PlaceholderTones.OneShot("combat.hit.metal", 2, 300));
        Assert.True(a.Max(s => Math.Abs((int)s)) < short.MaxValue / 3 && a.Any(s => s != 0));
        var l = PlaceholderTones.Loop("amb.road.wind");
        Assert.Equal(PlaceholderTones.Rate * 2, l.Length);
        Assert.True(Math.Abs(l[0] - l[^1]) < 3000);
    }

    [Fact]
    public void AU8_TheLicenceManifest_FlagsAFileWithoutARowAndAnyLicenceNotAllowed()
    {
        string manifest = File.ReadAllText(Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "assets", "audio", "THIRD_PARTY_AUDIO.md"));
        string root = Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "assets", "audio");
        var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).ToList();
        Assert.Empty(LicenceManifest.Validate(files, manifest));
        const string good = "| file | source | author | licence | terms |\n|---|---|---|---|---|\n| sfx/a.ogg | freesound.org/x | Ann | CC0 | |\n| sfx/b.ogg | studio | Bo | commissioned | terms/b.pdf |\n";
        Assert.Empty(LicenceManifest.Validate(["sfx/a.ogg", "sfx/b.ogg"], good));
        Assert.Contains(LicenceManifest.Validate(["sfx/a.ogg", "sfx/c.ogg"], good), p => p.StartsWith("sfx/c.ogg"));
        Assert.NotEmpty(LicenceManifest.Validate(["sfx/a.ogg"], good.Replace("CC0", "CC-BY-NC")));
        Assert.NotEmpty(LicenceManifest.Validate(["sfx/a.ogg"], good.Replace("CC0", "TBD")));
        Assert.NotEmpty(LicenceManifest.Validate(["sfx/b.ogg"], good.Replace("terms/b.pdf", "")));
        Assert.NotEmpty(LicenceManifest.Validate(["sfx/a.ogg"], good.Replace("| Ann |", "| TBD |")));
    }
}

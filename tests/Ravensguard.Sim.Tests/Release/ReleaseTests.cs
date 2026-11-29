using System.IO.Compression;
using System.Text;
using Ravensguard.Content;
using Ravensguard.Sim.Access;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Diagnostics;
using Ravensguard.Sim.Endings;
using Ravensguard.Sim.Platform;
using Ravensguard.Sim.Sites;
using Ravensguard.Sim.Tests.Dialogue;

namespace Ravensguard.Sim.Tests.Release;

/// <summary>Release spec 3.2 and 3.3 (P8-RL-1): RL-1 (builds), RL-2 (no dev code), RL-3 (no platform), RL-4 (achievements), RL-5 (crash consent), RL-6 (redaction).</summary>
public sealed class ReleaseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rg-rel-" + Guid.NewGuid().ToString("N"));
    private static readonly Lazy<ContentDatabase> Db = new(TalkKit.LoadBase);
    private static IReadOnlyList<AchievementDef> Defs => Db.Value.All<AchievementDef>().OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
    private static AchievementDef Def(string id) => Defs.Single(d => d.Id == id);

    public ReleaseTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }
    private string Sub(string n) { var p = Path.Combine(_root, n); Directory.CreateDirectory(p); return p; }
    private static string Repo => TalkKit.Root();
    private static T W<T>(Task<T> t) => t.GetAwaiter().GetResult();      // the tests are synchronous: the uploader's tasks are all completed ones

    // ------------------------------------------------------------------ achievements (RL-4)

    [Fact]
    public void RL4_About_thirty_achievements_all_sound_each_with_a_name_and_a_text()
    {
        var defs = Defs;
        Assert.InRange(defs.Count, 28, 32);
        Assert.Empty(AchievementRules.Problems(defs));
        var en = TalkKit.EnCsv();
        foreach (var d in defs)
        {
            Assert.True(en.ContainsKey(d.NameKey()) && en[d.NameKey()].Length > 0, d.NameKey());
            Assert.True(en.ContainsKey(d.TextKey()) && en[d.TextKey()].Length > 0, d.TextKey());
        }
        // each category has some, and the endings are all six
        foreach (var c in AchievementKinds.Categories) Assert.Contains(defs, d => d.Category == c);
        Assert.Equal(AmbitionTree.Endings.OrderBy(x => x), defs.Where(d => d.Trigger.Kind == "ending").Select(d => d.Trigger.Id).OrderBy(x => x));
        // the content names real things
        var ambitions = Db.Value.All<AmbitionDef>().Select(a => a.Id).ToHashSet();
        foreach (var d in defs.Where(d => d.Trigger.Kind == "ambition_done")) Assert.Contains(d.Trigger.Id, ambitions);
        var monsters = Db.Value.All<SiteMonsterDef>().Select(a => a.Id).ToHashSet();
        foreach (var d in defs.Where(d => d.Trigger.Kind == "monster_slain")) Assert.Contains(d.Trigger.Id, monsters);
        var chron = Db.Value.All<ChronicleTypeDef>().Select(a => a.Id).ToHashSet();
        foreach (var d in defs.Where(d => d.Trigger.Kind == "chronicle")) Assert.Contains(d.Trigger.Id, chron);
    }

    private static Chronicle Chron(params (string Type, Dictionary<string, string>? Data)[] entries)
    {
        var ids = new IdAllocator(); var c = new Chronicle();
        long t = 0;
        foreach (var (type, data) in entries)
            c.Add(new ChronicleEntry(ids.Allocate(IdKind.Event), new GameTime(t += 3600), type, [], [], data ?? new Dictionary<string, string>()));
        return c;
    }

    private static HashSet<string> Earn(AchievementFacts f) => AchievementRules.Earned(Defs, f).ToHashSet();

    [Fact]
    public void RL4_Each_achievement_unlocks_from_its_scripted_event_and_only_from_it()
    {
        var defs = Defs;
        var tree = new AmbitionTree(Db.Value.All<AmbitionDef>());
        AchievementFacts Take(HeroRecord? h = null, Chronicle? c = null, EndingBook? e = null, SiteBook? s = null, AmbitionFacts? a = null) => AchievementWatch.Take(defs, h, c, e, s, tree, a);
        Assert.Empty(Earn(Take()));                                                  // nothing happened: nothing earned
        Assert.Empty(Earn(Take(new HeroRecord { Name = "H", Origin = "o", AmbitionId = "regain_honour" })));

        // ambition steps: one step is one achievement and no more
        var hero = new HeroRecord { Name = "H", Origin = "o", AmbitionId = "regain_honour", Milestone = 1 };
        Assert.Equal(["ach.first_step"], Earn(Take(hero)).Order(StringComparer.Ordinal));
        hero.Milestone = 4;
        Assert.Equal(["ach.first_step"], Earn(Take(hero)).Order(StringComparer.Ordinal));   // 4 steps: not yet five
        hero.FinishAmbition(5, []);                                                      // regain_honour is done (4 steps), and it is a start ambition
        var done = Earn(Take(hero));
        Assert.Contains("ach.honour_regained", done); Assert.Contains("ach.first_ambition", done); Assert.Contains("ach.first_step", done);
        Assert.DoesNotContain("ach.five_steps", done); Assert.DoesNotContain("ach.three_ambitions", done); Assert.DoesNotContain("ach.free_at_last", done);
        // a second ambition's steps push the total over five
        hero.ChooseAmbition("make_your_fortune"); hero.Milestone = 1;
        Assert.Contains("ach.five_steps", Earn(Take(hero)));

        // the chronicle: the same ambition told by its entry alone earns the same achievement, a great one counts as great
        var byChron = Earn(Take(null, Chron(("ambition_done", new() { ["ambition"] = "be_free" }), ("great_ambition_done", new() { ["ambition"] = "found_a_dynasty" }))));
        Assert.Contains("ach.free_at_last", byChron); Assert.Contains("ach.great_ambition", byChron); Assert.Contains("ach.first_ambition", byChron);
        Assert.DoesNotContain("ach.three_ambitions", byChron);

        // endings: one per ending, and only that one
        foreach (var e in AmbitionTree.Endings)
        {
            var got = Earn(Take(null, null, new EndingBook { EndingId = e }));
            Assert.Equal(["ach.end_" + e], got.Order(StringComparer.Ordinal));
        }
        Assert.Contains("ach.end_crown", Earn(Take(null, Chron(("ending_taken", new() { ["ending"] = "crown" })))));

        // legends: a lair is slain once its book says so; a rumoured or met lair earns nothing
        var sites = new SiteBook();
        sites.Lairs[1] = new LairRecord { Kind = "draugr", Met = LairMet.Met };
        sites.Lairs[2] = new LairRecord { Kind = "lindworm", Met = LairMet.Rumoured };
        Assert.Empty(Earn(Take(null, null, null, sites)));
        sites.Lairs[1].Met = LairMet.Slain;
        var one = Earn(Take(null, null, null, sites));
        Assert.Equal(["ach.lair_one", "ach.slain_draugr"], one.Order(StringComparer.Ordinal));
        for (ulong i = 3; i < 8; i++) sites.Lairs[i] = new LairRecord { Kind = "barghest", Met = LairMet.Slain };
        var six = Earn(Take(null, null, null, sites));
        Assert.Contains("ach.lair_six", six); Assert.Contains("ach.lair_three", six); Assert.DoesNotContain("ach.slain_lindworm", six);

        // war: a siege that ends (the besieger leaves) is a siege held; one is not five
        var held = Earn(Take(null, Chron(("siege_abandoned", null))));
        Assert.Contains("ach.siege_held", held); Assert.DoesNotContain("ach.siege_held_five", held);
        Assert.Contains("ach.siege_held_five", Earn(Take(null, Chron(Enumerable.Repeat(("siege_abandoned", (Dictionary<string, string>?)null), 5).ToArray()))));
        Assert.DoesNotContain("ach.siege_held", Earn(Take(null, Chron(("siege_stormed", null)))));

        // conditions from the ambitions' vocabulary: the facts decide, and without facts nothing is earned
        Assert.Empty(Earn(Take()));
        var rich = new AmbitionFacts { WealthMites = 150_000, BattlesWon = 1, GuildOffice = true };
        var cond = Earn(Take(null, null, null, null, rich));
        Assert.Equal(["ach.first_battle", "ach.guild_office", "ach.hundred_gold"], cond.Order(StringComparer.Ordinal));
        rich.WealthMites = 1_000_000; rich.BattlesWon = 10; rich.FiefRank = 1;
        var more = Earn(Take(null, null, null, null, rich));
        Assert.Contains("ach.thousand_gold", more); Assert.Contains("ach.battles_ten", more); Assert.Contains("ach.landholder", more);
    }

    [Fact]
    public void RL4_Every_achievement_has_a_scripted_way_to_unlock()
    {
        // the rule is pure: every definition is reachable by some facts, none is earned by empty facts
        var empty = new AchievementFacts();
        foreach (var d in Defs) Assert.False(AchievementRules.Holds(d, empty), d.Id);
        var all = new AchievementFacts { StepsDone = 99, GreatDone = 1, SlainTotal = 9, Ambition = new AmbitionFacts { WealthMites = 99_000_000, BattlesWon = 99, GuildOffice = true, FiefRank = 4 } };
        foreach (var d in Defs)
        {
            if (d.Trigger.Kind == "ambition_done") all.AmbitionsDone.Add(d.Trigger.Id);
            if (d.Trigger.Kind == "monster_slain") all.Slain[d.Trigger.Id] = 1;
            if (d.Trigger.Kind == "chronicle") all.ChronicleCounts[d.Trigger.Id] = 99;
        }
        for (int i = 0; i < 9; i++) all.AmbitionsDone.Add("x" + i);
        foreach (var e in AmbitionTree.Endings) { all.EndingId = e; foreach (var d in Defs.Where(d => d.Trigger.Kind == "ending" && d.Trigger.Id == e)) Assert.True(AchievementRules.Holds(d, all), d.Id); }
        foreach (var d in Defs.Where(d => d.Trigger.Kind != "ending")) Assert.True(AchievementRules.Holds(d, all), d.Id);
    }

    [Fact]
    public void RL4_Watching_the_world_changes_nothing_in_it_and_the_book_is_sticky()
    {
        var c = Chron(("siege_abandoned", null), ("ambition_done", new() { ["ambition"] = "be_free" }));
        int before = c.Count; ulong hash = c.Hash();
        var hero = new HeroRecord { Name = "H", Origin = "o", AmbitionId = "make_your_fortune", Milestone = 2 };
        var tree = new AmbitionTree(Db.Value.All<AmbitionDef>());
        var f1 = AchievementWatch.Take(Defs, hero, c, null, null, tree);
        var f2 = AchievementWatch.Take(Defs, hero, c, null, null, tree);
        Assert.Equal(before, c.Count); Assert.Equal(hash, c.Hash()); Assert.Equal(2, hero.Milestone);
        Assert.Equal(AchievementRules.Earned(Defs, f1), AchievementRules.Earned(Defs, f2));       // the same state, the same answer, in id order

        var book = new AchievementBook();
        var first = book.Apply(AchievementRules.Earned(Defs, f1), 12, false);
        Assert.Equal(first.Order(StringComparer.Ordinal), first);
        Assert.Contains("ach.siege_held", first);
        Assert.Empty(book.Apply(AchievementRules.Earned(Defs, f1), 40, true));                    // earned once: no second unlock, the first day and mark stay
        Assert.Equal(12, book.Rows["ach.siege_held"].Day); Assert.False(book.Rows["ach.siege_held"].Ironman);
        Assert.Equal(["ach.end_crown"], book.Apply(["ach.end_crown", "ach.siege_held"], 50, true));   // a new one still comes, with the Ironman mark
        Assert.True(book.Rows["ach.end_crown"].Ironman);

        var store = new AchievementStore(Sub("profile"));
        store.Save(book);
        var back = store.Load();
        Assert.Equal(book.Rows.Select(kv => (kv.Key, kv.Value)), back.Rows.Select(kv => (kv.Key, kv.Value)));
        File.WriteAllText(Path.Combine(Sub("profile"), AchievementStore.FileName), "{ not json");
        Assert.Equal(0, store.Load().Count);                                                     // a damaged file is an empty book, not a crash
    }

    // ------------------------------------------------------------------ the platform (RL-3, D10)

    [Fact]
    public void RL3_Without_a_store_the_game_runs_on_NoPlatform_and_says_nothing_to_it()
    {
        var log = new List<string>();
        Assert.Same(NoPlatform.Instance, PlatformChooser.Choose(null, log.Add));
        Assert.Same(NoPlatform.Instance, PlatformChooser.Choose(() => null));                       // Steam is not running
        Assert.Same(NoPlatform.Instance, PlatformChooser.Choose(() => throw new DllNotFoundException("steam_api64"), log.Add));      // the library is missing
        Assert.Contains(log, l => l.Contains("without it"));
        var p = NoPlatform.Instance;
        Assert.False(p.IsAvailable); Assert.Equal("", p.UserName); Assert.False(p.UnlockAchievement("ACH_X")); Assert.False(p.CloudWrite("a", "b")); Assert.False(p.CloudRead("a", out _));
        p.Pump(); p.Dispose();
        // the achievements still unlock and are kept, and the sync to the platform is a no-op
        var book = new AchievementBook(); book.Apply(["ach.first_step"], 1, false);
        Assert.Equal(0, AchievementSync.Push(p, book, Defs.ToDictionary(d => d.Id, d => d.PlatformName())));
        Assert.Equal(1, book.Count);
        // settings: no cloud, no change
        var s = new PlayerSettings { VolMusic = 33 };
        var r = SettingsCloud.Reconcile(p, s, 5);
        Assert.Same(s, r.Settings); Assert.False(r.Pulled); Assert.False(r.Pushed);
    }

    [Fact]
    public void A_store_backend_that_runs_is_chosen_and_told_the_book_once()
    {
        var mem = new MemoryPlatform();
        Assert.Same(mem, PlatformChooser.Choose(() => mem));
        var book = new AchievementBook(); book.Apply(["ach.first_step", "ach.end_crown", "ach.gone_from_content"], 1, false);
        var ids = Defs.ToDictionary(d => d.Id, d => d.PlatformName());
        Assert.Equal(2, AchievementSync.Push(mem, book, ids));                                      // the id no content knows is left alone
        Assert.Equal(["ACH_END_CROWN", "ACH_FIRST_STEP"], mem.Unlocked.ToArray());
        Assert.Equal(0, AchievementSync.Push(mem, book, ids));                                      // already there: nothing is sent twice
        Assert.Equal(Defs.Count, Defs.Select(d => d.PlatformName()).Distinct().Count());
    }

    [Fact]
    public void D10_Only_the_settings_go_to_the_cloud_the_newer_side_wins_and_the_display_stays_local()
    {
        var mem = new MemoryPlatform();
        var mine = new PlayerSettings { VolMusic = 20, ResolutionW = 1920, ResolutionH = 1080, UiScale = 2, Flashes = false };
        // first start: nothing in the cloud, so the local settings go up
        var r1 = SettingsCloud.Reconcile(mem, mine, 100);
        Assert.True(r1.Pushed); Assert.False(r1.Pulled);
        Assert.Equal(["settings.json"], mem.Files.Keys.ToArray());                                // settings only: no save, no consent, no report
        var cloud = SettingsCloud.Unpack(mem.Files["settings.json"])!.Value;
        Assert.Equal(100, cloud.Stamp);
        Assert.All(cloud.Pairs.Keys, k => Assert.DoesNotContain("display/", k));                   // the window belongs to the machine
        Assert.Equal("20", cloud.Pairs["audio/music_volume"]);

        // a second machine, older settings: the cloud is newer, so it wins, except for its own display
        var other = new PlayerSettings { VolMusic = 80, ResolutionW = 1280, ResolutionH = 720, UiScale = 1, Flashes = true };
        var r2 = SettingsCloud.Reconcile(mem, other, 50);
        Assert.True(r2.Pulled); Assert.Equal(20, r2.Settings.VolMusic); Assert.False(r2.Settings.Flashes);
        Assert.Equal(1280, r2.Settings.ResolutionW); Assert.Equal(1, r2.Settings.UiScale); Assert.Equal(100, r2.Stamp);
        // a newer local change wins and replaces the cloud copy
        var r3 = SettingsCloud.Reconcile(mem, other, 500);
        Assert.True(r3.Pushed); Assert.Equal(80, SettingsCloud.Apply(mine, SettingsCloud.Unpack(mem.Files["settings.json"])!.Value.Pairs).VolMusic);
        // the same stamp is a no-op; a damaged cloud file is overwritten; the cloud off sends nothing
        Assert.False(SettingsCloud.Reconcile(mem, other, 500).Pushed);
        mem.Files["settings.json"] = "garbage"; Assert.True(SettingsCloud.Reconcile(mem, other, 500).Pushed);
        var off = new MemoryPlatform(cloud: false);
        Assert.False(SettingsCloud.Reconcile(off, mine, 1).Pushed); Assert.Empty(off.Files); Assert.False(SettingsCloud.Push(off, mine, 2));
    }

    // ------------------------------------------------------------------ crash reports (RL-5, RL-6, D9)

    private sealed class FakeTransport(params TransportResult[] script) : ICrashTransport
    {
        public readonly List<(Uri Url, string Id, string Version, long Length)> Requests = [];
        private int _i;
        public Task<TransportResult> PostAsync(Uri endpoint, string reportId, string gameVersion, Stream body, long length, CancellationToken ct)
        {
            Requests.Add((endpoint, reportId, gameVersion, length));
            var r = script.Length == 0 ? new TransportResult(200) : script[Math.Min(_i, script.Length - 1)];
            _i++;
            return Task.FromResult(r);
        }
    }

    private static readonly Redactor Alice = new("/home/alice", "alice", "/home/alice/.local/share/godot/app_userdata/Ravensguard");

    private (ReportBuilder Builder, string Reports, string Profile, string Zip) CrashRig(ReportKind kind = ReportKind.Crash, string crashText = "System.InvalidOperationException: boom\n   at Foo.Bar() in /home/alice/src/Foo.cs:line 5")
    {
        string profile = Sub("profile"), reports = Path.Combine(_root, "reports"), logs = Sub("logs");
        var consent = new ConsentStore(profile, reports); consent.Accept();
        string log = Path.Combine(logs, "game.log"); File.WriteAllText(log, "start\nloaded /home/alice/.local/share/godot/app_userdata/Ravensguard/saves/a.sav\n");
        var b = new ReportBuilder(consent, Alice, reports);
        var req = new ReportRequest
        {
            Kind = kind, CrashText = crashText, LogPath = log, WhatHappened = "alice's game stopped at C:\\Users\\alice\\Desktop\\x",
            Session = new SessionHeader { Build = new BuildInfo { Version = "1.0.0", Git = "abc1234", ContentHash = "e9b1", Mods = [new ModRef("base", "1.0.0", "h")] }, System = SystemInfo.Detect() },
            ContentManifestJson = "{\"hash\":\"e9b1\",\"mods\":[\"base\"]}", SettingsJson = "{}",
        };
        var res = b.Write(req);
        return (b, reports, profile, res.Path);
    }

    [Fact]
    public void RL5_A_forced_crash_makes_the_zip_and_asks_no_and_unasked_send_nothing()
    {
        var (_, reports, profile, zip) = CrashRig();
        Assert.True(File.Exists(zip));
        Assert.Equal("crash", CrashUploader.KindOf(zip, out var id)); Assert.Equal(6, id.Length);
        var ep = CrashEndpoint.Resolve("https://reports.example.test/crash", null);
        var choices = new UploadChoiceStore(profile);
        Assert.Equal(UploadChoice.Unasked, choices.Current);
        Assert.True(CrashUploadPolicy.ShouldAsk(ep, choices.Current));                                // an address is set and the player has not answered: ask
        var net = new FakeTransport();
        var up = new CrashUploader(() => ep, () => choices.Current, net, reports, "1.0.0");
        Assert.Empty(W(up.RunAsync())); Assert.Empty(net.Requests);                               // unasked: nothing is sent

        choices.Set(UploadChoice.Never);                                                              // "no"
        Assert.False(CrashUploadPolicy.ShouldAsk(ep, choices.Current));                               // asked once
        Assert.Empty(W(up.RunAsync())); Assert.Empty(net.Requests);                               // a test endpoint sees no request
        Assert.False(File.Exists(CrashUploader.SidecarPath(zip)));                                    // and nothing was even marked
        Assert.True(File.Exists(zip));                                                                // the zip stays local

        choices.Set(UploadChoice.Always);                                                             // turned on in Settings later
        var sent = W(up.RunAsync());
        Assert.Single(sent); Assert.Equal(UploadState.Sent, sent[0].State); Assert.Single(net.Requests);
        Assert.Equal(("https://reports.example.test/crash", id, "1.0.0"), (net.Requests[0].Url.ToString(), net.Requests[0].Id, net.Requests[0].Version));
        Assert.Empty(W(up.RunAsync())); Assert.Single(net.Requests);                              // sent once, never again
        choices.Set(UploadChoice.Never);
        Assert.Equal(UploadChoice.Never, choices.Current);                                            // and it can be turned off again
    }

    [Fact]
    public void RL5_With_no_address_nothing_is_sent_whatever_the_player_said_and_the_address_must_be_safe()
    {
        var (_, reports, profile, zip) = CrashRig();
        new UploadChoiceStore(profile).Set(UploadChoice.Always);
        var net = new FakeTransport();
        var up = new CrashUploader(() => CrashEndpoint.Resolve("", null), () => new UploadChoiceStore(profile).Current, net, reports, "1.0.0");
        Assert.Empty(W(up.RunAsync())); Assert.Empty(net.Requests); Assert.True(File.Exists(zip));
        Assert.False(CrashUploadPolicy.ShouldAsk(null, UploadChoice.Unasked));                       // no address, no question
        // only https (or http to this machine); a file address overrides the build setting; a comment line is skipped
        Assert.Null(CrashEndpoint.Resolve(null, null)); Assert.Null(CrashEndpoint.Resolve("  ", "\n# none\n"));
        Assert.Null(CrashEndpoint.Resolve("http://reports.example.test/x", null)); Assert.Null(CrashEndpoint.Resolve("ftp://a/b", null)); Assert.Null(CrashEndpoint.Resolve("not a url", null));
        Assert.NotNull(CrashEndpoint.Resolve("http://127.0.0.1:8080/x", null)); Assert.NotNull(CrashEndpoint.Resolve("http://localhost/x", null));
        Assert.Equal("https://b.example.test/", CrashEndpoint.Resolve("https://a.example.test/", "# set by the owner\nhttps://b.example.test/\n")!.ToString());
        Assert.DoesNotContain("crash_report_url=\"h", File.ReadAllText(Path.Combine(Repo, "src", "Ravensguard.Game", "project.godot")));    // empty by default in the build
    }

    [Fact]
    public void D9_Retries_waits_limits_and_the_kinds_that_are_sent()
    {
        var (_, reports, profile, zip) = CrashRig();
        var ep = new Uri("https://reports.example.test/c");
        var waits = new List<TimeSpan>();
        CrashUploader Make(ICrashTransport t) => new(() => ep, () => UploadChoice.Always, t, reports, "1.0.0", delay: (d, _) => { waits.Add(d); return Task.CompletedTask; });

        // a server fault twice, then fine: three tries, with the waits 2 s and 8 s
        var flaky = new FakeTransport(new TransportResult(503), new TransportResult(0, "timeout"), new TransportResult(200));
        var o = W(Make(flaky).UploadAsync(ep, zip));
        Assert.Equal((UploadState.Sent, 3), (o.State, o.Attempts)); Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8)], waits);
        Assert.True(CrashUploader.ReadSidecar(zip).Sent);

        // all three fail: the launch is counted; after three launches the report is given up on and stays on the disk
        var (_, reports2, profile2, zip2) = CrashRig();
        var down = new FakeTransport(new TransportResult(500));
        var up2 = new CrashUploader(() => ep, () => UploadChoice.Always, down, reports2, "1.0.0", delay: (_, _) => Task.CompletedTask);
        for (int launch = 1; launch <= CrashUploadLimits.MaxLaunches; launch++)
        {
            var r = W(up2.RunAsync()); Assert.Single(r); Assert.Equal(UploadState.Failed, r[0].State);
            Assert.Equal(launch, CrashUploader.ReadSidecar(zip2).Launches);
        }
        Assert.Equal(CrashUploadLimits.MaxLaunches * CrashUploadLimits.AttemptsPerRun, down.Requests.Count);
        Assert.Empty(W(up2.RunAsync())); Assert.True(File.Exists(zip2));

        // a 4xx is the server saying no: one try, no retry, given up
        var (_, reports3, _, zip3) = CrashRig();
        var no = new FakeTransport(new TransportResult(403));
        var o3 = W(new CrashUploader(() => ep, () => UploadChoice.Always, no, reports3, "1.0.0", delay: (_, _) => Task.CompletedTask).UploadAsync(ep, zip3));
        Assert.Equal((UploadState.Failed, 1), (o3.State, o3.Attempts)); Assert.Single(no.Requests);
        
        // a transport that throws is a failed try, not a crash
        var boom = new ThrowingTransport();
        var o4 = W(new CrashUploader(() => ep, () => UploadChoice.Always, boom, reports3, "1.0.0", delay: (_, _) => Task.CompletedTask).UploadAsync(ep, CrashRig().Zip));
        Assert.Equal(UploadState.Failed, o4.State);
    }

    private sealed class ThrowingTransport : ICrashTransport
    {
        public Task<TransportResult> PostAsync(Uri endpoint, string reportId, string gameVersion, Stream body, long length, CancellationToken ct) => throw new IOException("network down at C:\\Users\\alice");
    }

    [Fact]
    public void D9_A_bug_report_made_with_F8_is_never_posted_and_old_reports_are_left()
    {
        var (_, reports, _, bugZip) = CrashRig(ReportKind.Bug);
        var net = new FakeTransport();
        var ep = new Uri("https://reports.example.test/c");
        var up = new CrashUploader(() => ep, () => UploadChoice.Always, net, reports, "1.0.0");
        Assert.Empty(up.Pending());
        Assert.Equal(UploadState.Skipped, W(up.UploadAsync(ep, bugZip)).State); Assert.Empty(net.Requests);
        var (_, reports2, _, crashZip) = CrashRig();
        File.SetLastWriteTimeUtc(crashZip, DateTime.UtcNow.AddDays(-CrashUploadLimits.MaxAgeDays - 1));
        Assert.Empty(new CrashUploader(() => ep, () => UploadChoice.Always, net, reports2, "1.0.0").Pending());
        // at most three reports a launch, the newest first
        string dir = Sub("many");
        for (int i = 0; i < 5; i++) { var z = Path.Combine(dir, $"report-{i}.zip"); File.Copy(crashZip, z); File.SetLastWriteTimeUtc(z, DateTime.UtcNow.AddHours(-i)); }
        var pend = new CrashUploader(() => ep, () => UploadChoice.Always, net, dir, "1.0.0").Pending();
        Assert.Equal(["report-0.zip", "report-1.zip", "report-2.zip"], pend.Select(p => Path.GetFileName(p)!).ToArray());
    }

    [Fact]
    public void D9_A_big_report_loses_its_heavy_files_first_and_one_that_is_still_too_big_stays_local()
    {
        string zip = Path.Combine(Sub("big"), "report-big.zip");
        var rnd = new Random(1);
        using (var fs = File.Create(zip))
        using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            void Put(string n, int size) { var b = new byte[size]; rnd.NextBytes(b); var e = z.CreateEntry(n, CompressionLevel.NoCompression); using var s = e.Open(); s.Write(b); }
            Put("report.json", 100); Put("crash.txt", 1000); Put("autosave.bin", 4000); Put("screenshot.png", 500);
        }
        string? slim = ReportSlimmer.Fit(zip, 2500, Sub("work"));
        Assert.NotNull(slim); Assert.NotEqual(zip, slim);
        using (var z = ZipFile.OpenRead(slim!))
        {
            Assert.NotNull(z.GetEntry("crash.txt")); Assert.NotNull(z.GetEntry("report.json")); Assert.Null(z.GetEntry("autosave.bin")); Assert.NotNull(z.GetEntry("left_out.txt"));
        }
        Assert.Same(zip, ReportSlimmer.Fit(zip, long.MaxValue, Sub("work")));
        Assert.Null(ReportSlimmer.Fit(zip, 10, Sub("work2")));
    }

    [Fact]
    public void RL6_A_report_has_no_user_name_and_no_path_outside_user_slash_slash()
    {
        var redactor = Alice.WithNames("Aleksandra Q");        // the store account's display name
        string profile = Sub("profile"), reports = Path.Combine(_root, "reports");
        var consent = new ConsentStore(profile, reports); consent.Accept();
        string log = Path.Combine(Sub("logs"), "game.log");
        File.WriteAllText(log, string.Join("\n", new[]
        {
            "boot as alice on /home/alice/.local/share/godot/app_userdata/Ravensguard",
            "save /home/alice/.local/share/godot/app_userdata/Ravensguard/saves/a.sav written",
            "mod C:\\Users\\alice\\Documents\\mods\\x loaded; also D:\\Games\\Ravensguard\\mods\\y and /opt/godot/bin/godot and /tmp/x/y.txt",
            "welcome Aleksandra Q; res://content/base/mod.json and user://logs/game.log are fine",
        }));
        string autosave = Path.Combine(_root, "autosave.sav"); File.WriteAllBytes(autosave, [1, 2, 3]);
        var req = new ReportRequest
        {
            Kind = ReportKind.Crash, LogPath = log, AutosavePath = autosave,
            CrashText = "System.IO.IOException: cannot open /home/alice/.local/share/godot/app_userdata/Ravensguard/saves/a.sav\n   at Ravensguard.Game.Foo.Bar() in /home/runner/work/Ravensguard/src/Foo.cs:line 12\n   at X in C:\\Users\\alice\\src\\Y.cs:line 3\nAleksandra Q",
            WhatHappened = "alice, Aleksandra Q and ~/stuff in /var/lib/x/", Where = new() { ["screen"] = "/Users/alice/Desktop/shot.png" },
            Session = new SessionHeader { Build = new BuildInfo { Version = "1.0.0", Mods = [new ModRef("mod_/home/alice/m", "1", "h")] }, System = SystemInfo.Detect() },
            ContentManifestJson = "{\"path\":\"/home/alice/mods\"}", SettingsJson = "{\"dir\":\"C:\\\\Users\\\\alice\\\\x\"}",
        };
        var res = new ReportBuilder(consent, redactor, reports).Write(req);
        using var zip = ZipFile.OpenRead(res.Path);
        var bad = new System.Text.RegularExpressions.Regex(@"(?i)alice|aleksandra|/home/|/Users/|/opt/|/tmp/|/var/|/root/|(?<![A-Za-z])[A-Za-z]:[\\/]|\\Users\\");
        var absolute = new System.Text.RegularExpressions.Regex(@"(?<![\w:/.<>~])/[\w.-]+/");
        int texts = 0;
        foreach (var e in zip.Entries.Where(e => e.Name is not ("autosave.bin" or "screenshot.png" or "replay.trace")))
        {
            using var r = new StreamReader(e.Open()); string t = r.ReadToEnd(); texts++;
            Assert.False(bad.IsMatch(t), $"{e.FullName}: {bad.Match(t).Value}");
            Assert.False(absolute.IsMatch(t), $"{e.FullName}: {absolute.Match(t).Value}");
        }
        Assert.True(texts >= 6);
        string crash = new StreamReader(zip.GetEntry("crash.txt")!.Open()).ReadToEnd();
        Assert.Contains("Foo.cs:line 12", crash); Assert.Contains("Y.cs:line 3", crash);              // a developer still reads the file and line
        string logTail = new StreamReader(zip.GetEntry("log_tail.txt")!.Open()).ReadToEnd();
        Assert.Contains("user://saves/a.sav", logTail.Replace("user://saves/a.sav", "user://saves/a.sav"));
        Assert.Contains("res://content/base/mod.json", logTail); Assert.Contains("user://logs/game.log", logTail);
        Assert.Contains("user://saves/a.sav", crash);
        // the platform name never enters a report except through the redactor, and the plain files of an unconsented crash are scrubbed the same way
        string plain = Sub("plain");
        var (path, isZip) = new ReportBuilder(new ConsentStore(Sub("noconsent")), redactor, reports).WriteCrash(req, plain);
        Assert.False(isZip); Assert.Equal(plain, path);
        foreach (var f in Directory.GetFiles(plain)) Assert.False(bad.IsMatch(File.ReadAllText(f)), f);
    }

    // ------------------------------------------------------------------ builds and no dev code (RL-1, RL-2)

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Repo, .. parts]));

    [Fact]
    public void RL2_The_dev_console_and_inspector_are_compiled_out_of_a_release_build()
    {
        foreach (var f in new[] { "UI/DevConsole.cs", "Debug/SimInspector.cs" })
        {
            string t = Read("src", "Ravensguard.Game", f).Replace("\r\n", "\n");
            int first = t.IndexOf("#if DEBUG", StringComparison.Ordinal);
            Assert.True(first >= 0, f + " has no #if DEBUG");
            Assert.True(t[..first].Trim().Length == 0, f + ": code before the #if DEBUG");
            Assert.EndsWith("#endif", t.TrimEnd());
        }
        string app = Read("src", "Ravensguard.Game", "scripts", "App.cs").Replace("\r\n", "\n");
        int c = app.IndexOf("new DevConsole", StringComparison.Ordinal), i = app.IndexOf("new Debug.SimInspector", StringComparison.Ordinal);
        Assert.True(c > 0 && i > 0);
        int ifPos = app.LastIndexOf("#if DEBUG", Math.Min(c, i), StringComparison.Ordinal), endPos = app.IndexOf("#endif", Math.Max(c, i), StringComparison.Ordinal);
        Assert.True(ifPos >= 0 && endPos > 0, "App.cs creates the dev tools outside #if DEBUG");
        Assert.DoesNotContain("#else", app[ifPos..endPos]);
    }

    [Fact]
    public void RL2_No_Debug_hook_of_the_street_view_or_the_smoke_drivers_sits_outside_if_DEBUG()
    {
        // P8-CL-3: every Debug* member of StreetView (any partial) is inside #if DEBUG, so a release build carries none of the staged hooks.
        var decl = new System.Text.RegularExpressions.Regex(@"^\s{4}(?:(?:public|internal|private|protected|static|async|override)\s+)*[\w<>\[\],?().\s]*?\bDebug\w*\s*(\(|=>|\{|$)");
        var hits = new List<string>();
        string dir = Path.Combine(Repo, "src", "Ravensguard.Game", "World");
        foreach (var f in Directory.EnumerateFiles(dir, "StreetView*.cs"))
        {
            int depth = 0; int n = 0;
            foreach (var raw in File.ReadLines(f))
            {
                n++; string line = raw.TrimStart();
                if (line.StartsWith("#if", StringComparison.Ordinal)) depth++;
                else if (line.StartsWith("#endif", StringComparison.Ordinal)) depth--;
                else if (depth == 0 && raw.StartsWith("    ", StringComparison.Ordinal) && !raw.StartsWith("     ", StringComparison.Ordinal) && !line.StartsWith("//", StringComparison.Ordinal) && decl.IsMatch(raw))
                    hits.Add($"{Path.GetFileName(f)}:{n}: {line}");
            }
        }
        Assert.Empty(hits);
        foreach (var f in new[] { "Debug/Phase3Smoke.cs", "Debug/PolishSmoke.cs", "Debug/BattleCommandSmoke.cs", "UI/NewGame/NewGameDebug.cs" })
        {
            string t = Read("src", "Ravensguard.Game", f).Replace("\r\n", "\n");
            Assert.StartsWith("#if DEBUG", t);
            Assert.EndsWith("#endif", t.TrimEnd());
        }
    }

    [Fact]
    public void RL2_No_code_writes_the_dev_only_source_reason()
    {
        var hits = new List<string>();
        foreach (var root in new[] { "Ravensguard.Game", "Ravensguard.Sim", "Ravensguard.Content" })
            foreach (var f in Directory.EnumerateFiles(Path.Combine(Repo, "src", root), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains(".godot")))
                foreach (var line in File.ReadLines(f)) if (line.Contains("SourceReason.DevOnly", StringComparison.Ordinal)) hits.Add(Path.GetFileName(f));
        Assert.Empty(hits);
    }

    [Fact]
    public void RL1_The_export_presets_the_ci_job_and_the_version_stamp_are_in_place()
    {
        string presets = Read("src", "Ravensguard.Game", "export_presets.cfg");
        Assert.Contains("name=\"Windows Desktop\"", presets); Assert.Contains("name=\"Linux\"", presets);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(presets, @"\[preset\.\d+\]\n").Count);
        Assert.Contains("dotnet/include_scripts_content=false", presets);
        foreach (var excl in new[] { "localization/audit/*", "*.md" }) Assert.Contains(excl, presets);
        string wf = Read(".github", "workflows", "release.yml");
        Assert.Contains("tags:", wf); Assert.Contains("windows", wf, StringComparison.OrdinalIgnoreCase); Assert.Contains("ubuntu", wf, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("--smoke", wf); Assert.Contains("--selftest", wf); Assert.Contains("stamp", wf, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(Repo, "tools", "release", "build.sh")));
        Assert.True(File.Exists(Path.Combine(Repo, "tools", "release", "stamp.py")) || File.Exists(Path.Combine(Repo, "tools", "release", "stamp.sh")));
        Assert.True(File.Exists(Path.Combine(Repo, "docs", "release", "builds.md")));
        Assert.True(File.Exists(Path.Combine(Repo, "THIRD_PARTY.md")));
        var v = Read("VERSION").Trim();
        Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$", v);
    }

    [Fact]
    public void TR8_Only_the_one_transport_file_touches_the_network()
    {
        var banned = new[] { "System.Net.Http", "System.Net.Sockets", "System.Net.WebSockets", "HttpClient", "HTTPRequest", "WebSocketPeer", "ENetMultiplayerPeer", "TcpClient", "UdpClient" };
        var hits = new List<string>();
        foreach (var root in new[] { "Ravensguard.Game", "Ravensguard.Sim", "Ravensguard.Content" })
            foreach (var f in Directory.EnumerateFiles(Path.Combine(Repo, "src", root), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains(".godot")))
            {
                string text = File.ReadAllText(f);
                foreach (var b in banned) if (text.Contains(b, StringComparison.Ordinal)) hits.Add(Path.GetRelativePath(Repo, f).Replace('\\', '/') + ": " + b);
            }
        Assert.All(hits, h => Assert.StartsWith("src/Ravensguard.Game/Diagnostics/HttpCrashTransport.cs:", h));
        Assert.True(hits.Count > 0, "the transport file is expected to exist");
        Assert.DoesNotContain("System.Net.Http", typeof(CrashUploader).Assembly.GetReferencedAssemblies().Select(a => a.Name));
    }
}

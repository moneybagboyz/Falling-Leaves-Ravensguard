using MessagePack;
using Ravensguard.Content;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Codex;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Onboarding;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Dialogue;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Onboarding;

/// <summary>P8-CX-2 (phase-8 codex and onboarding spec, gates CX-7 to CX-11; CX-12 is the game's self-test and <c>ControlsPagesTests</c>): the hint audit and levels, quiet in danger, the chained first hour and the defeat chain.</summary>
public class OnboardingV2Tests(ITestOutputHelper output)
{
    static ContentDatabase Db => OnbKit.Db;
    static readonly IReadOnlyList<HintDef> Hints = OnboardingContent.From(OnbKit.Db).Hints;
    static string Text(string k) => TalkKit.EnCsv()[k];
    static HintEngine Make(HintSetting s, HintProfile? p = null) => new(Hints, p ?? new HintProfile { Setting = s }, Text, a => "[" + a + "]");

    static void RaiseAll(HintEngine e, double at)
    {
        foreach (var h in Hints)
        {
            long v = h.Trigger.Args.TryGetValue("min", out var m) ? long.Parse(m) : 0;
            e.Raise(h.Trigger.Event, h.Trigger.Args.GetValueOrDefault("kind", ""), v, at);
        }
    }

    static List<string> Drain(HintEngine e, double start = 0)
    {
        var shown = new List<string>(); double t = start;
        for (int i = 0; i < 400; i++, t += 7) { RaiseAll(e, t); var x = e.Next(t, false); if (x != null) shown.Add(x.Id); }
        return shown;
    }

    // ------------------------------------------------------------------ CX-7

    [Fact]
    public void CX7_Every_entry_has_a_trigger_or_is_manual_only_and_every_hint_names_an_entry()
    {
        var pages = Db.All<CodexEntryDef>().ToList();
        var ids = pages.Select(p => p.Id).ToHashSet();
        var bad = new List<string>();
        foreach (var d in pages)
        {
            if (d.ManualOnly) continue;
            switch (d.Unlock.Kind)
            {
                case "event": if (!CodexBook.IsKnownEvent(d.Unlock.Event)) bad.Add($"{d.Id}: the event '{d.Unlock.Event}' is raised by nothing"); break;
                case "monster": break;
                default: bad.Add($"{d.Id}: unlock '{d.Unlock.Kind}' with no trigger and not manual_only"); break;
            }
        }
        var csv = TalkKit.EnCsv();
        foreach (var h in Hints)
        {
            if (h.Codex.Length == 0) { bad.Add($"{h.Id}: names no Codex entry"); continue; }
            bool ok = h.Codex.StartsWith("man.", StringComparison.Ordinal) ? ids.Contains(h.Codex)
                : h.Codex.StartsWith("rule.controls.", StringComparison.Ordinal) || h.Codex.StartsWith("rule.", StringComparison.Ordinal) && CodexBook.RulePageIds.Contains(h.Codex[5..]);
            if (!ok) bad.Add($"{h.Id}: the Codex entry '{h.Codex}' does not exist");
            if (!CodexBook.IsKnownEvent(h.Trigger.Event)) bad.Add($"{h.Id}: the event '{h.Trigger.Event}' is not in the closed list");
            if (!csv.ContainsKey(h.Text)) bad.Add($"{h.Id}: {h.Text} is not in en.csv");
            if (h.Level is not ("essential" or "full")) bad.Add($"{h.Id}: level '{h.Level}'");
        }
        // the newer systems each have a page and a hint that names it (living wildlife, hand fishing, gambling, the stews, bees, contests, minstrels, town walls, harbours) and so do the new contexts
        foreach (var id in new[] { "wildlife", "hand_fishing", "gambling", "stews", "beekeeping", "contests", "minstrels", "town_walls", "harbours", "armoury", "helm" })
        {
            if (!ids.Contains("man." + id)) bad.Add($"man.{id}: no page");
            else if (!Hints.Any(h => h.Codex == "man." + id)) bad.Add($"man.{id}: no hint names it");
        }
        foreach (var ev in new[] { "tactical_opened", "orderwheel_opened", "armoury_opened", "helm_taken", "ambitions_opened", "epilogue_shown" })
            if (!Hints.Any(h => h.Trigger.Event == ev)) bad.Add($"no first-use hint for {ev}");
        output.WriteLine($"{pages.Count} pages, {Hints.Count} hints, {pages.Count(p => p.ManualOnly)} manual only");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    // ------------------------------------------------------------------ CX-8

    [Fact]
    public void CX8_Off_fires_none_minimal_only_essential_and_full_all_each_once_a_run()
    {
        var off = Make(HintSetting.Off); Assert.Empty(Drain(off)); Assert.Empty(off.Shown);

        var min = Make(HintSetting.Minimal); var m = Drain(min);
        var essential = Hints.Where(h => h.Level == "essential").Select(h => h.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.True(essential.Count >= 12);
        Assert.Equal(essential, m.OrderBy(x => x, StringComparer.Ordinal).ToList());

        var full = Make(HintSetting.Full); var f = Drain(full);
        Assert.Equal(Hints.Count, f.Count); Assert.Equal(Hints.Count, f.Distinct().Count());
        Assert.Empty(Drain(full, 10_000));                                              // the same events again: nothing, a hint fires once a run

        // a new run on the same profile: the profile's counts say nothing was missed, a fresh run set fires them again only when the profile is reset too
        var p = new HintProfile { Setting = HintSetting.Full };
        var a = Make(HintSetting.Full, p); Assert.Equal(Hints.Count, Drain(a).Count);
        var b = Make(HintSetting.Full, p); Assert.Empty(Drain(b));                      // another world, same profile: still not re-taught
        p.ResetSeen(); Assert.Equal(Hints.Count, Drain(Make(HintSetting.Full, p)).Count);
    }

    [Fact]
    public void CX8_The_seen_set_and_the_level_are_saved_with_the_run_as_optional_keys()
    {
        var b = new OnboardingBook { Origin = "peddler", MentorId = "caravan_master" };
        var e = Make(HintSetting.Full); e.RunSeen = b.HintsSeen;
        e.Raise("trade_opened", "", 0, 0); e.Raise("job_board_seen", "", 0, 0);
        Assert.NotNull(e.Next(1, false)); Assert.NotNull(e.Next(8, false));
        Assert.Equal(2, b.HintsSeen.Count);
        b.HintLevel = HintSetting.Minimal; b.SecondJob = new EntityId(77); b.HasSecondJob = true; b.SecondDone = true;
        var bytes = MessagePackSerializer.Serialize(OnboardingSave.Capture(b));
        var back = MessagePackSerializer.Deserialize<OnboardingSave>(bytes).Restore();
        Assert.Equal(b.HintsSeen, back.HintsSeen); Assert.Equal(HintSetting.Minimal, back.HintLevel);
        Assert.True(back.HasSecondJob && back.SecondDone); Assert.Equal(77UL, back.SecondJob.Value);
        // a restored run does not show them again
        var again = Make(HintSetting.Full); again.RunSeen = back.HintsSeen; again.Raise("trade_opened", "", 0, 0); Assert.Null(again.Next(1, false));
        // an old save (no keys) opens with nothing seen
        var old = new OnboardingBook { Origin = "peddler" };
        var plain = MessagePackSerializer.Deserialize<OnboardingSave>(MessagePackSerializer.Serialize(OnboardingSave.Capture(old))).Restore();
        Assert.Empty(plain.HintsSeen); Assert.Null(plain.HintLevel); Assert.False(plain.HasSecondJob);
    }

    // ------------------------------------------------------------------ CX-9

    [Fact]
    public void CX9_No_hint_shows_during_a_fight_and_the_queued_one_shows_after()
    {
        var e = Make(HintSetting.Full);
        e.Raise("trade_opened", "", 0, 0);
        e.SetDanger(true, 1);                                                           // a fight begins
        for (double t = 1; t < 400; t += 3) Assert.Null(e.Next(t, false));              // a long fight: nothing, and the queued hint does not age out
        Assert.Equal(1, e.Pending);
        e.Raise("job_board_seen", "", 0, 400);                                          // raised in the fight too
        e.SetDanger(false, 401);                                                        // the fight is over
        var first = e.Next(401, false); Assert.NotNull(first);
        Assert.Equal("hint.job_board", first!.Id);                                      // the higher priority first (70 against 50); the trade hint follows
        Assert.Equal("hint.trade", e.Next(408, false)!.Id);
    }

    [Fact]
    public void CX9_The_highest_priority_queued_in_a_fight_shows_first_after_it()
    {
        var e = Make(HintSetting.Full);
        e.SetDanger(true, 0); e.Raise("trade_opened", "", 0, 1); e.Raise("job_board_seen", "", 0, 1);
        Assert.Null(e.Next(2, false));
        e.SetDanger(false, 100);
        var ids = new List<string>(); for (double t = 100; t < 130; t += 7) if (e.Next(t, false) is { } x) ids.Add(x.Id);
        Assert.Equal(["hint.job_board", "hint.trade"], ids);
    }

    // ------------------------------------------------------------------ CX-10

    [Fact]
    public void CX10_All_eight_origins_complete_the_chain_to_the_first_branch_choice()
    {
        var reports = new List<BotReport>();
        foreach (var o in OnbKit.Origins)
        {
            var rep = FirstHourBot.Play(OnbKit.NewWorld(), Db, o, 1234, chain: true);
            output.WriteLine(rep.Render());
            reports.Add(rep);
        }
        Assert.Equal(8, reports.Count);
        Assert.All(reports, r => Assert.True(r.Passed && r.ChainRan && r.Chain is { Finished: true }, r.Render()));
        Assert.All(reports, r => { Assert.NotEmpty(r.Chain!.Offer); Assert.Contains(r.Chain.Chosen, r.Chain.Offer); Assert.Equal(8, r.Steps); });
        Assert.All(reports, r => Assert.Equal(r.Chain!.Offer[0], r.Chain.Chosen));
    }

    [Fact]
    public void CX10_The_mentors_word_carries_every_condition_of_every_start_ambition()
    {
        var tree = new AmbitionTree(Db.All<AmbitionDef>());
        var origins = OnbKit.Origins;
        foreach (var o in origins)
        {
            var amb = tree.Get(o.Ambition)!;
            var f = new AmbitionFacts();
            foreach (var s in amb.Steps) foreach (var c in s.Conditions) OnboardingChain.Satisfy(f, c);
            foreach (var s in amb.Steps) Assert.True(AmbitionRules.StepDone(s, f), $"{amb.Id}/{s.Id} is not satisfied by the mentor's word");
        }
        // before the second contract is paid the chain stops at the first step the hero's own facts do not meet
        var hero = HeroRecord.FromOrigin("T", false, origins.First(o => o.Ambition == "regain_honour"));
        var r = OnboardingChain.Carry(tree, hero, new AmbitionFacts(), false, 1, true);
        Assert.False(r.Finished); Assert.Equal(0, r.Vouched); Assert.Equal("regain_honour", hero.AmbitionId);
        var r2 = OnboardingChain.Carry(tree, hero, new AmbitionFacts(), true, 1, true);
        Assert.True(r2.Finished); Assert.Equal(4, r2.Vouched); Assert.Equal(r2.Offer[0], hero.AmbitionId);
        Assert.Contains("regain_honour", hero.AmbitionsDone.Select(d => d.Id));
    }

    [Fact]
    public void CX10_Every_origin_has_a_second_contract_the_vouch_only_reaches_the_start_ambition()
    {
        foreach (var o in OnbKit.Origins) Assert.True(OnboardingContent.From(Db).Of(o.Id)!.SecondTitle.Length > 0, o.Id + " has no second contract");
        var tree = new AmbitionTree(Db.All<AmbitionDef>());
        var hero = HeroRecord.FromOrigin("T", false, OnbKit.Origins.First());
        var f = new AmbitionFacts(); OnboardingChain.VouchRest(tree, hero, "someone_elses_ambition", f);
        Assert.Equal(0, f.Followers); Assert.Empty(f.Ranks); Assert.Empty(f.Trust);
        OnboardingChain.VouchRest(tree, hero, hero.AmbitionId, f);
        Assert.True(f.Trust.Count + f.Ranks.Count + f.Items.Count + f.Skills.Count + f.Followers + f.Reputation.Count + f.PlaceKinds.Count + f.BuildingKinds.Count + (int)f.CoinPence + f.Contracts > 0);
    }

    // ------------------------------------------------------------------ CX-11

    static readonly EntityId Hero = new(5000);
    static ChronicleEntry E(Chronicle c, ulong id, string type, CauseKind kind, ulong? cause = null, EntityId? who = null)
    {
        var e = new ChronicleEntry(new EntityId(id), new GameTime((long)id * 3600), type, [who ?? Hero], [cause is { } ce ? new Cause(kind, new EntityId(ce)) : new Cause(kind)], new Dictionary<string, string>());
        c.Add(e); return e;
    }

    [Fact]
    public void CX11_A_scripted_defeat_shows_three_to_six_links_each_with_a_lesson_line_and_an_entry_link()
    {
        var lessons = DefeatChain.Lessons(Db); var csv = TalkKit.EnCsv(); var pages = Db.All<CodexEntryDef>().Select(p => p.Id).ToHashSet();
        var c = new Chronicle();
        E(c, 1, "famine_winter", CauseKind.Famine); E(c, 2, "sickness", CauseKind.Illness, 1); E(c, 3, "robbed_on_road", CauseKind.Crime, 2);
        E(c, 4, "wounded", CauseKind.Wound, 3); E(c, 5, "fight_lost", CauseKind.Battle, 4);
        var links = DefeatChain.Build(c, new HashSet<ulong> { Hero.Value }, lessons);
        Assert.InRange(links.Count, 3, 6); Assert.Equal(5, links.Count);
        Assert.Equal(5UL, links[^1].Entry.Value);                                        // newest last
        Assert.Equal(new ulong[] { 1, 2, 3, 4, 5 }, links.Select(l => l.Entry.Value).ToArray());
        foreach (var l in links)
        {
            Assert.True(l.LessonKey.Length > 0 && csv.ContainsKey(l.LessonKey), $"{l.TypeId}: no lesson line");
            Assert.True(pages.Contains(l.CodexId), $"{l.TypeId}: the lesson links to '{l.CodexId}', which is not a page");
        }
        Assert.Equal("man.bandages", links[3].CodexId);                                  // a wound that bled out: a bandage stops bleeding
        Assert.Contains("linen", csv[links[3].LessonKey]);
    }

    [Fact]
    public void CX11_A_long_chain_keeps_the_newest_six_and_a_short_one_is_made_up_to_three()
    {
        var lessons = DefeatChain.Lessons(Db);
        var c = new Chronicle();
        E(c, 1, "a", CauseKind.Famine); for (ulong i = 2; i <= 9; i++) E(c, i, "step", CauseKind.Wound, i - 1);
        var links = DefeatChain.Build(c, new HashSet<ulong> { Hero.Value }, lessons);
        Assert.Equal(6, links.Count); Assert.Equal(9UL, links[^1].Entry.Value); Assert.Equal(4UL, links[0].Entry.Value);

        var s = new Chronicle();
        var other = new EntityId(9999);
        E(s, 1, "born", CauseKind.Other); E(s, 2, "someone_else", CauseKind.Crime, who: other); E(s, 3, "hired", CauseKind.Trade); E(s, 4, "lost_a_fight", CauseKind.Battle);
        var few = DefeatChain.Build(s, new HashSet<ulong> { Hero.Value }, lessons);
        Assert.Equal(3, few.Count); Assert.Equal(4UL, few[^1].Entry.Value);
        Assert.DoesNotContain(few, l => l.Entry.Value == 2);                            // an entry that does not name him is not his link
        Assert.Empty(DefeatChain.Build(new Chronicle(), new HashSet<ulong> { Hero.Value }, lessons));
        Assert.Equal(few.Select(l => l.Entry), DefeatChain.Build(s, new HashSet<ulong> { Hero.Value }, lessons).Select(l => l.Entry));   // same chronicle, same chain
    }

    [Fact]
    public void CX11_Every_cause_kind_has_a_lesson_line_a_manual_page_and_no_money_word()
    {
        var lessons = DefeatChain.Lessons(Db); var csv = TalkKit.EnCsv(); var pages = Db.All<CodexEntryDef>().Select(p => p.Id).ToHashSet();
        foreach (var k in Enum.GetValues<CauseKind>())
        {
            Assert.True(lessons.TryGetValue(k.ToString(), out var row), $"no lesson for {k}");
            Assert.True(csv.TryGetValue(row!.TextKey(), out var text) && text.Length > 20, $"no words for {k}");
            Assert.Contains(row.Codex, pages);
            Assert.DoesNotMatch(@"\b(crowns?|mites|cr)\b", text);
        }
    }

    // ------------------------------------------------------------------ the Journal's Ambitions tab

    [Fact]
    public void The_ambitions_tab_view_shows_the_steps_the_progress_and_what_needs_the_hero()
    {
        var tree = new AmbitionTree(Db.All<AmbitionDef>()); var means = Db.All<MeansDef>().ToList();
        var csv = TalkKit.EnCsv();
        foreach (var id in AmbitionRules.Ruled) Assert.True(csv.ContainsKey("amb_cond_" + id), "no tab text for the condition " + id);
        var hero = HeroRecord.FromOrigin("T", false, OnbKit.Origins.First(o => o.Ambition == "be_free"));
        var f = new AmbitionFacts(); f.PlaceKinds.Add("village");
        var v = AmbitionTabView.Of(hero, tree, f, means);
        Assert.True(v.HasAmbition); Assert.Equal("be_free", v.Id);
        Assert.Equal(AmbitionStepState.Current, v.Steps[0].State); Assert.Equal(AmbitionRules.Full, v.Steps[0].ProgressPm);
        Assert.Equal(AmbitionStepState.Later, v.Steps[2].State);
        // a step that holds on a condition the AI has no means for says it needs the hero
        var realm = new AmbitionStepDef { Id = "crown_him", Name = "x", Conditions = [new ConditionRefDef { Id = "rules_realm" }, new ConditionRefDef { Id = "founded_faction" }] };
        Assert.True(means.Where(m => m.Condition is "rules_realm" or "founded_faction").All(m => m.Directive == "none"));
        var amb = new AmbitionDef { Id = "t_great", Name = "T", Description = "d", Tier = "great", Ending = "crown", Steps = [realm] };
        var t2 = new AmbitionTree([amb]); var h2 = HeroRecord.FromOrigin("T", false, OnbKit.Origins.First()); h2.AmbitionId = "t_great";
        var v2 = AmbitionTabView.Of(h2, t2, new AmbitionFacts(), means);
        Assert.True(v2.Steps[0].NeedsYou); Assert.Equal("rules_realm", v2.Steps[0].LimitingCondition);
        var h3 = HeroRecord.FromOrigin("T", false, OnbKit.Origins.First()); h3.AmbitionId = ""; h3.Offered.Add("earn_a_fief");
        var none = AmbitionTabView.Of(h3, tree, f, means);
        Assert.False(none.HasAmbition); Assert.Single(none.Offered);
    }
}

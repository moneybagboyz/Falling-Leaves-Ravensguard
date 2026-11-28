using System;
using System.Collections.Generic;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>A fighter as the audio side sees him: a position and whether he is in contact; read from a snapshot, never written.</summary>
public readonly record struct Combatant(long XMm, long YMm, bool InContact, bool Mounted);

/// <summary>
/// The battle bed (audio spec 3.3). Above 24 fighters in contact within 60 m of the listener, single blows below priority 14 stop and three loops play (clash, shouts, horses) whose
/// volumes follow the counts in contact, foot and horse. The bed lets go 2 s after the count falls to 24 or fewer, so it does not flutter at the edge.
/// </summary>
public sealed class BattleBed
{
    public const int Threshold = 24;
    public const float RadiusM = 60f;
    public const int PriorityFloor = 14;
    public const int HoldMs = 2000;
    public const string Clash = "bed.clash", Shouts = "bed.shouts", Horses = "bed.horses";

    long _belowSince = -1;
    public bool Active { get; private set; }
    public int Foot { get; private set; }
    public int Horse { get; private set; }
    public int Suppressed { get; private set; }

    public void Update(long nowMs, Listener l, IReadOnlyList<Combatant> fighters)
    {
        int foot = 0, horse = 0;
        double r2 = (double)RadiusM * RadiusM * 1e6;
        foreach (var f in fighters)
        {
            if (!f.InContact) continue;
            double dx = f.XMm - l.XMm, dy = f.YMm - l.YMm;
            if (dx * dx + dy * dy > r2) continue;
            if (f.Mounted) horse++; else foot++;
        }
        Foot = foot; Horse = horse;
        if (foot + horse > Threshold) { Active = true; _belowSince = -1; }
        else if (Active)
        {
            if (_belowSince < 0) _belowSince = nowMs;
            if (nowMs - _belowSince >= HoldMs) { Active = false; _belowSince = -1; }
        }
    }

    /// <summary>A single blow of this priority is held back while the bed plays; deaths, bone breaks, horns and the hero's own blows are not.</summary>
    public bool Blocks(int priority, bool exempt, bool hero)
    {
        bool block = Active && priority < PriorityFloor && !exempt && !hero;
        if (block) Suppressed++;
        return block;
    }

    /// <summary>The volume of each loop, 0 to 1: the clash follows everyone in contact, the shouts the crowd, the horses the riders.</summary>
    public float Level(string loop) => !Active ? 0f : loop switch
    {
        Clash => Math.Clamp((Foot + Horse) / 100f, 0.2f, 1f),
        Shouts => Math.Clamp((Foot + Horse) / 150f, 0.15f, 1f),
        Horses => Math.Clamp(Horse / 30f, 0f, 1f),
        _ => 0f,
    };
}

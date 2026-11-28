using System;
using System.Collections.Generic;
using System.Linq;
using Ravensguard.Content;

namespace Ravensguard.Game.Audio.Engine;

public enum MusicMood { Calm, Tension, Battle }

/// <summary>
/// The adaptive music of the audio spec (3.5), kept to D4 (ambient and minimal). The state: tension starts when a hostile is within 60 m or a warning shows; battle when the hero's side is
/// in contact; back to tension after 20 s with no contact, and to calm after 60 s with no hostile near. Each state has 2 to 4 stems that crossfade in 4 s, and a change of stems waits for the
/// bar. Calm is mostly silence: it enters silent, plays a piece, then waits 60 to 180 s again. The random source is the Game's own (the sim never reads it).
/// </summary>
public sealed class MusicDirector
{
    public const int FadeMs = 4000, ContactHoldMs = 20_000, HostileHoldMs = 60_000, SilenceMinMs = 60_000, SilenceMaxMs = 180_000, DefaultBarMs = 4000, DefaultPieceMs = 90_000;

    readonly Func<int, int, int> _rand;
    readonly List<MusicDef> _sets;
    readonly Fader _fader = new();
    long _sinceContact = long.MaxValue / 4, _sinceHostile = long.MaxValue / 4;
    int _barPos;
    bool _committed;
    MusicMood _playingState;
    bool _calmSilent = true;
    int _calmLeft;

    public MusicMood State { get; private set; } = MusicMood.Calm;
    public string Culture { get; set; } = "";
    public IReadOnlyDictionary<string, float> Levels => _fader.Levels;
    public bool CalmSilent => _calmSilent;

    public MusicDirector(IEnumerable<MusicDef> sets, Func<int, int, int> rand)
    {
        _sets = [.. sets.OrderBy(s => s.Id, StringComparer.Ordinal)];
        _rand = rand;
        _calmLeft = rand(SilenceMinMs, SilenceMaxMs + 1);
    }

    MusicDef? SetFor(MusicMood s)
    {
        string name = s.ToString().ToLowerInvariant();
        return _sets.FirstOrDefault(m => m.State == name && m.Culture == Culture) ?? _sets.FirstOrDefault(m => m.State == name && m.Culture.Length == 0);
    }

    public string FileOf(string stem)
    {
        foreach (var m in _sets)
        {
            int i = m.Stems.IndexOf(stem);
            if (i >= 0) return i < m.Files.Count ? m.Files[i] : "";
        }
        return "";
    }

    public void Update(int dtMs, bool hostileNear, bool warning, bool contact)
    {
        _sinceContact = contact ? 0 : _sinceContact + dtMs;
        _sinceHostile = hostileNear || warning || contact ? 0 : _sinceHostile + dtMs;
        var before = State;
        if (contact) State = MusicMood.Battle;
        else if (State == MusicMood.Battle && _sinceContact >= ContactHoldMs) State = MusicMood.Tension;
        else if (State == MusicMood.Calm && (hostileNear || warning)) State = MusicMood.Tension;
        else if (State == MusicMood.Tension && _sinceHostile >= HostileHoldMs) State = MusicMood.Calm;
        if (State == MusicMood.Calm && before != MusicMood.Calm) { _calmSilent = true; _calmLeft = _rand(SilenceMinMs, SilenceMaxMs + 1); }

        if (State == MusicMood.Calm)
        {
            _calmLeft -= dtMs;
            if (_calmLeft <= 0)
            {
                _calmSilent = !_calmSilent;
                _calmLeft = _calmSilent ? _rand(SilenceMinMs, SilenceMaxMs + 1) : (SetFor(MusicMood.Calm)?.LengthMs ?? DefaultPieceMs);
            }
        }

        // a change of stems waits for the bar of the piece that plays now
        int bar = Math.Max(500, (SetFor(_playingState)?.BarMs) ?? DefaultBarMs);
        _barPos += dtMs;
        bool edge = _barPos >= bar;
        if (edge) _barPos %= bar;
        if (!_committed || edge)
        {
            _committed = true;
            _playingState = State;
            var set = State == MusicMood.Calm && _calmSilent ? null : SetFor(State);
            _fader.SetTargets(set == null ? [] : set.Stems.Take(4).Select(s => (s, 1f)));
        }
        _fader.Step(dtMs, FadeMs);
    }
}

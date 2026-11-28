using System;
using System.Collections.Generic;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>Named loop levels that move toward their targets in a fixed time (3 s for ambience, 4 s for music layers): a full swing takes <c>fadeMs</c>.</summary>
public sealed class Fader
{
    readonly Dictionary<string, float> _level = new(StringComparer.Ordinal), _target = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, float> Levels => _level;
    public float Level(string id) => _level.TryGetValue(id, out var v) ? v : 0f;

    /// <summary>Everything not named fades to 0; what is named fades to its level.</summary>
    public void SetTargets(IEnumerable<(string Id, float Level)> targets)
    {
        foreach (var k in new List<string>(_target.Keys)) _target[k] = 0f;
        foreach (var (id, lv) in targets) { _target[id] = lv; if (!_level.ContainsKey(id)) _level[id] = 0f; }
    }

    public void Step(int dtMs, int fadeMs)
    {
        float d = fadeMs <= 0 ? 1f : dtMs / (float)fadeMs;
        foreach (var k in new List<string>(_level.Keys))
        {
            float t = _target.GetValueOrDefault(k), v = _level[k];
            v = t > v ? Math.Min(t, v + d) : Math.Max(t, v - d);
            if (v <= 0f && t <= 0f) { _level.Remove(k); _target.Remove(k); } else _level[k] = v;
        }
    }
}

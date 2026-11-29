using System.Collections.Generic;
using Godot;
using Ravensguard.Sim.Live;

namespace Ravensguard.Game.World;

/// <summary>
/// Draws the animals the wildlife bridge holds in the bubble (P8-LV-1): one small body per animal, a coloured oval with a head and a pair of ears or horns by kind, standing on its feet so it
/// sorts with the people and the scenery. Holds no state of the game: every frame the live list says what exists and where, and nodes of animals that left it are freed. Positions are
/// smoothed between the two last sim positions like the people are.
/// </summary>
public sealed partial class WildlifeSprites
{
    const int Tile = 32;
    readonly Node2D _parent;
    readonly Dictionary<ulong, BeastNode> _nodes = new();
    readonly HashSet<ulong> _seen = new();

    public WildlifeSprites(Node2D parent) { _parent = parent; }
    public int Count => _nodes.Count;

    public void Sync(IReadOnlyList<LiveAnimal> live, long originXM, long originYM, float alpha, bool visible)
    {
        _seen.Clear();
        foreach (var a in live)
        {
            _seen.Add(a.Id);
            if (!_nodes.TryGetValue(a.Id, out var n)) { n = new BeastNode(a.Kind); _nodes[a.Id] = n; _parent.AddChild(n); }
            double x = a.PrevXMm + (a.XMm - a.PrevXMm) * (double)alpha, y = a.PrevYMm + (a.YMm - a.PrevYMm) * (double)alpha;
            n.Position = new Vector2(Mathf.Round((float)((x / 1000.0 - originXM) * Tile)), Mathf.Round((float)((y / 1000.0 - originYM) * Tile)));
            n.Visible = visible; n.Face(a.HeadX, a.Mode);
        }
        foreach (var id in new List<ulong>(_nodes.Keys))
            if (!_seen.Contains(id)) { _nodes[id].QueueFree(); _nodes.Remove(id); }
    }

    /// <summary>One animal: a few shapes drawn about its feet.</summary>
    sealed partial class BeastNode : Node2D
    {
        readonly BeastKind _kind; int _dir = 1; BeastMode _mode;
        public BeastNode(BeastKind kind) { _kind = kind; }
        public void Face(int headX, BeastMode mode) { int d = headX < -100 ? -1 : headX > 100 ? 1 : _dir; if (d != _dir || mode != _mode) { _dir = d; _mode = mode; QueueRedraw(); } }

        static (Color Body, int Len, int High) Look(BeastKind k) => k switch
        {
            BeastKind.Deer => (new Color(0.62f, 0.42f, 0.24f), 13, 8),
            BeastKind.Boar => (new Color(0.28f, 0.22f, 0.18f), 12, 7),
            BeastKind.Wolf => (new Color(0.50f, 0.50f, 0.52f), 11, 6),
            BeastKind.Bear => (new Color(0.30f, 0.20f, 0.14f), 16, 11),
            BeastKind.Sheep => (new Color(0.92f, 0.90f, 0.84f), 10, 7),
            BeastKind.Cattle => (new Color(0.55f, 0.40f, 0.30f), 16, 10),
            BeastKind.Pig => (new Color(0.88f, 0.66f, 0.64f), 11, 7),
            BeastKind.Poultry => (new Color(0.86f, 0.72f, 0.40f), 5, 4),
            BeastKind.Dog => (new Color(0.66f, 0.50f, 0.32f), 8, 5),
            BeastKind.Cat => (new Color(0.35f, 0.35f, 0.38f), 6, 4),
            _ => (new Color(0.20f, 0.20f, 0.24f), 4, 3),
        };

        public override void _Draw()
        {
            var (body, len, high) = Look(_kind); int s = _dir;
            if (_kind == BeastKind.Bird) { DrawLine(new Vector2(-3, -10), new Vector2(0, -12), body, 1f); DrawLine(new Vector2(0, -12), new Vector2(3, -10), body, 1f); return; }
            DrawRect(new Rect2(-len / 2f, -high - 2, len, high), body);                                           // body
            DrawRect(new Rect2(s * len / 2f - (s < 0 ? 4 : 0), -high - 5, 4, 4), body.Darkened(0.12f));            // head
            DrawRect(new Rect2(-len / 2f + 1, -2, 2, 2), body.Darkened(0.35f)); DrawRect(new Rect2(len / 2f - 3, -2, 2, 2), body.Darkened(0.35f));   // legs
            if (_kind == BeastKind.Deer) DrawRect(new Rect2(s * len / 2f - (s < 0 ? 3 : 0), -high - 8, 1, 3), new Color(0.8f, 0.75f, 0.6f));
            if (_mode == BeastMode.Rest) DrawRect(new Rect2(-len / 2f, -2, len, 2), body.Darkened(0.2f));
            if (_mode == BeastMode.Flee) DrawRect(new Rect2(-len / 2f - 2, -high - 3, 1, 1), new Color(1, 1, 1, 0.7f));
        }
    }
}

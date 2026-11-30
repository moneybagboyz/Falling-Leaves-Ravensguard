using System;
using System.Collections.Generic;
using Godot;
using Ravensguard.Game.Presentation;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Live;

namespace Ravensguard.Game.World;

/// <summary>
/// Construction workers walking to their pieces (P8-PP-2, presentation polish 2.2): the same layered rig figures as the people the LODBridge holds, walked at the bridge's pace toward the cell the sim has them at
/// (<see cref="WalkerStep"/>), a hammer-work pose while they work and a jog while they walk. Holds no game state: the crew list of the construction view says who exists and where; figures of workers who left it are
/// freed. Nodes are children of the street's y-sorted layer, so they pass behind and in front of the scenery as people do.
/// </summary>
public sealed class WalkerSprites
{
    const int Tile = 32;
    readonly Node2D _parent; readonly RigAtlas _rig;
    readonly Dictionary<EntityId, Figure> _nodes = [];
    readonly List<Want> _wants = [];
    double _t;

    /// <summary>A worker as the view reads it: who, where the sim has them (region cells), the level, whether they are at work, and whether they are skilled (a smith's figure) or not (a peasant's).</summary>
    public readonly record struct Want(EntityId Id, string Name, int X, int Y, int Z, bool Working, bool Skilled);

    sealed class Figure { public RigActor Actor = null!; public float X, Y; public bool Skilled; public Label? Name; }

    public WalkerSprites(Node2D parent, RigAtlas rig) { _parent = parent; _rig = rig; }

    public int Count => _nodes.Count;

    /// <summary>The crew as of the latest construction view (called when the view changes, not every frame).</summary>
    public void SetWants(IEnumerable<Want> wants) { _wants.Clear(); _wants.AddRange(wants); }

    /// <summary>Every frame: walks each figure a step toward its station. <paramref name="originX"/>, <paramref name="originY"/> are the region cell at the street's frame origin.</summary>
    public void Frame(double dt, int originX, int originY, int viewZ, bool visible, bool names)
    {
        _t += dt;
        var seen = new HashSet<EntityId>();
        foreach (var w in _wants)
        {
            seen.Add(w.Id);
            float tx = (w.X - originX) * Tile + Tile / 2f, ty = (w.Y - originY) * Tile + Tile - 2;
            if (!_nodes.TryGetValue(w.Id, out var f) || f.Skilled != w.Skilled)
            {
                if (f != null) f.Actor.QueueFree();
                string outfit = w.Skilled ? "traveller" : "peasant";
                var app = Ravensguard.Sim.People.Appearance.Of(w.Id.Value, Ravensguard.Sim.People.Sex.Male, -1);
                f = new Figure { Actor = new RigActor(_rig, outfit, PeopleLooks.WithHair(_rig.Outfits[outfit], app)), Skilled = w.Skilled, X = tx - WalkerStep.ArriveFromPx, Y = ty };
                f.Actor.Paint(app);
                _nodes[w.Id] = f; _parent.AddChild(f.Actor);
            }
            bool walking = WalkerStep.Move(ref f.X, ref f.Y, tx, ty, (float)dt, out float dx, out float dy);
            f.Actor.Position = new Vector2(MathF.Round(f.X), MathF.Round(f.Y));
            bool here = visible && w.Z == viewZ;
            f.Actor.Visible = here;
            var facing = walking ? (Math.Abs(dx) >= Math.Abs(dy) ? (dx > 0 ? Facing.East : Facing.West) : dy > 0 ? Facing.South : Facing.North) : Facing.South;
            int salt = (int)(w.Id.Counter % 7);
            if (walking) f.Actor.Pose(facing, "jog", (int)(_t * 8) + salt);
            else f.Actor.Pose(facing, "idle", (int)(_t / (w.Working ? 0.3 : 0.7)) + salt);       // a hammer works on a quicker beat than a rest
            if (names && here)
            {
                f.Name ??= MakeName(f.Actor, w.Name);
                f.Name.Visible = true;
            }
            else if (f.Name != null) f.Name.Visible = false;
        }
        if (_nodes.Count == seen.Count) return;
        foreach (var id in new List<EntityId>(_nodes.Keys))
            if (!seen.Contains(id)) { _nodes[id].Actor.QueueFree(); _nodes.Remove(id); }
    }

    static Label MakeName(Node parent, string text)
    {
        var l = new Label { Text = text, Position = new Vector2(-60, -84), CustomMinimumSize = new Vector2(120, 0), HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "HintLabel", MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 50 };
        parent.AddChild(l);
        return l;
    }
}

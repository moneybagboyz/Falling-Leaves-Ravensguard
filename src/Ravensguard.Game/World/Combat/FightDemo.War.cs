using Ravensguard.Sim.Combat.Melee2;

namespace Ravensguard.Game.World.Combat;

/// <summary>P8-PP-1g: <c>--shot-what war</c>, the war machines of the approved art laid out by hand beside two soldiers (for scale): wagons with boards down and up in the three faction rows and an end view with a chain between two of them, the chariot at its eight facings, three chevaux, the siege ladder's four frames and the tower with its drawbridge up and down.</summary>
public partial class FightDemo
{
    void StageWar(Fighter hero)
    {
        var v = _view;
        // soldiers beside the first wagons, for scale
        hero.X = -17000; hero.Y = -5200; _w.Fighters[1 - _w.Fighters.IndexOf(hero)].X = -15500; _w.Fighters[1 - _w.Fighters.IndexOf(hero)].Y = -5000;
        v.DemoWar.Clear(); v.DemoChains.Clear();
        const int Y0 = -9000;
        v.DemoWar.Add(new WarProp(WarKind.Wagon, -20000, Y0, 128, 0, 0, 0));          // boards down, rolling west
        v.DemoWar.Add(new WarProp(WarKind.Wagon, -14000, Y0, 0, 0, 0, 2));            // boards down, rolling east
        v.DemoWar.Add(new WarProp(WarKind.Wagon, -8000, Y0, 128, 0, 1));              // boards up: Ravensguard red
        v.DemoWar.Add(new WarProp(WarKind.Wagon, -1500, Y0, 128, 1, 1));              // House Vell blue
        v.DemoWar.Add(new WarProp(WarKind.Wagon, 5000, Y0, 128, 2, 1));               // Ashby green
        v.DemoWar.Add(new WarProp(WarKind.Wagon, 10500, Y0, 192, 0, 1));              // seen end on
        v.DemoChains.Add((-6400, Y0 + 400, -3100, Y0 + 400));
        for (int q = 0; q < 8; q++) v.DemoWar.Add(new WarProp(WarKind.Chariot, -21000 + q * 6000, -1500, q * 32, q == 3 ? 1 : 0, 0, q % 4));
        foreach (int x in new[] { -21000, -19000, -17000 }) v.DemoWar.Add(new WarProp(WarKind.Cheval, x, 3500, 0, 0));
        for (int i = 0; i < 4; i++) v.DemoWar.Add(new WarProp(WarKind.Ladder, -9000 + i * 5500, 9500, 0, 0, i));
        v.DemoWar.Add(new WarProp(WarKind.Tower, 17000, 12500, 0, 0, 0));
        v.DemoWar.Add(new WarProp(WarKind.Tower, 27000, 12500, 0, 0, 1));
        v.FocusOn(4000, 1500);
        v.Advance(1);
        v.Zoom = 0.9f;
    }
}

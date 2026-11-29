using System.Collections.Generic;
using System.Threading.Tasks;
using Ravensguard.Game.UI;
using Ravensguard.Sim.Codex;

namespace Ravensguard.Game.World;

/// <summary>
/// The street view's side of the manual (P8-CX-1, codex spec 3.1): the manual's pages are added to the world's Codex on the main thread (the words come from <c>tr()</c>), every event the hint engine is
/// told also opens the pages that wait for it, and the world's state (a siege, an army, a lair's stage) is looked at from the tick worker's barrier every few seconds.
/// </summary>
public partial class StreetView
{
    bool _manualReady; double _manualClock; Task<ManualWatch.Look>? _manualLook;

    /// <summary>Adds the manual to the Codex once (the world's content and the game's language).</summary>
    void EnsureManual()
    {
        if (_manualReady || _world.Codex is not { } codex || _source?.Content is not { } db) return;
        codex.AddManual(db, GameText.Instance);
        _manualReady = true;
    }

    void ManualOpened(IReadOnlyList<CodexEntry> opened)
    {
        if (opened.Count == 0) return;
        if (opened.Count <= 2) foreach (var e in opened) _router?.ShowToast(L.F("CODEX_NEW_ENTRY", e.Title));
        else _router?.ShowToast(L.F("CODEX_NEW_ENTRIES", opened.Count));
    }

    /// <summary>An event of the hint engine's list happened: the pages that wait for it open.</summary>
    void RaiseManual(string ev, string kind, long value)
    {
        if (!_manualReady || _world.Codex is not { } codex) return;
        ManualOpened(codex.RaiseManual(ev, kind, value));
    }

    /// <summary>Per frame: the first call adds the manual; every five real seconds the world is looked at (at a barrier) and the answer applied when it comes.</summary>
    void ManualTick(double delta)
    {
        EnsureManual();
        if (!_manualReady || _world.Codex is not { } codex) return;
        if (_manualLook is { IsCompleted: true } done)
        {
            _manualLook = null;
            if (done.IsCompletedSuccessfully)
            {
                ManualOpened(ManualWatch.Apply(done.Result, codex));
                foreach (var ev in done.Result.Events) if (ev is not ("gaming_seen" or "stews_seen")) _hints?.Raise(ev, "", 0, _obReal);   // P8-CX-2: what the world shows is also a hint's event (the pages are open already); P8-CL-2: not the vices, whose hints wait for the hero to meet one (the vice screen raises them)
            }
        }
        if ((_manualClock += delta) < 5 || _manualLook != null || Runtime is not { } rt) return;
        _manualClock = 0;
        _manualLook = Bar(rt, () => ManualWatch.Take(rt.State));
    }

    /// <summary>The Codex is about to open: the numbers are read from the content as it is now, and the words in the language of now.</summary>
    void RefreshManual()
    {
        EnsureManual();
        if (_manualReady && _world.Codex is { } codex && _source?.Content is { } db) codex.RefreshManual(GameText.Instance, db);
    }
}

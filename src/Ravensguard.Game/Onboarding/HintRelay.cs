namespace Ravensguard.Game.Onboarding;

/// <summary>
/// P8-CX-2 (codex spec 3.2, new contexts get a first-use hint): the screens that are not the street view (the tactical overlay, the order wheel, the Armoury, the Ambitions tab, the epilogue) tell the hint engine
/// and the Codex that they were opened, through this one door. The street view sets <see cref="Sink"/> while it is on screen; with none set nothing happens.
/// </summary>
public static class HintRelay
{
    public static System.Action<string, string, long>? Sink { get; set; }
    public static void Raise(string ev, string kind = "", long value = 0) => Sink?.Invoke(ev, kind, value);
}

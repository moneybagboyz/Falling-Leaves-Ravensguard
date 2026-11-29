using System.Linq;
using Godot;
using Ravensguard.Sim.Endings;

namespace Ravensguard.Game;

/// <summary>
/// P8-LC-1 (LC-3, localisation 3.2): the pseudo-locale <c>xx</c>, made at start from the English table: every row through <see cref="PseudoLocale.Expand"/> (accented letters, guillemets at both ends, 35% longer,
/// placeholders and BBCode tags kept). It is built, not stored, so it can never fall behind <c>en.csv</c>. <c>-- --locale xx</c> starts the game in it; with <c>--smoke</c> that is the pseudo-locale pass of CI at 960 x 540.
/// </summary>
public static class PseudoTranslation
{
    public const string Locale = "xx";

    /// <summary>True while the game runs in the pseudo-locale.</summary>
    public static bool Active { get; private set; }

    /// <summary>Builds the pseudo translation from the loaded English one and makes it the current locale. Returns the number of rows, or -1 when there is no English table to build from.</summary>
    public static int Install()
    {
        // the shipped translation is compressed (an optimised table that cannot list its rows), so the pseudo table is built from the source file: a development and CI tool, which a release export (no .csv) does not offer
        var file = Godot.FileAccess.Open("res://localization/en.csv", Godot.FileAccess.ModeFlags.Read);
        if (file == null) return -1;
        string csv = file.GetAsText();
        file.Close();
        var xx = new Translation { Locale = Locale };
        int n = 0;
        foreach (var row in Ravensguard.Sim.Trade.EnCsv.Rows(csv).Skip(1))
        {
            if (row.Count < 2 || row[0].Length == 0 || row[1].Length == 0) continue;
            xx.AddMessage(row[0], PseudoLocale.Expand(row[1].Replace("\\n", "\n")));
            n++;
        }
        TranslationServer.AddTranslation(xx);
        TranslationServer.SetLocale(Locale);
        Active = TranslationServer.GetLocale() == Locale;
        return Active ? n : -1;
    }

    /// <summary>Back to English (the pseudo table stays registered).</summary>
    public static void Remove() { TranslationServer.SetLocale("en"); Active = false; }
}

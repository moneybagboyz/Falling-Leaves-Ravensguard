using System.Linq;
using Godot;
using Ravensguard.Content;
using Ravensguard.Game.Platform;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Platform;

namespace Ravensguard.Game.UI;

/// <summary>
/// The list of achievements (release spec 3.2, D10), a tab of the settings screen so it opens from the title and in a run. They are shown here with or without Steam: the count, each group, the name and the text
/// of what is earned (a hidden one keeps its text until then), the day it was earned and the Ironman mark. Nothing here writes anything.
/// </summary>
public static class AchievementsTab
{
    public static Control Build()
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(v);
        var defs = AchievementService.Defs; var book = AchievementService.Book;
        int got = defs.Count(d => book.Has(d.Id));
        v.AddChild(UiKit.Title(L.F("ach_ui_count", got, defs.Count)));
        v.AddChild(UiKit.Hint(L.T("ach_ui_note"), true));
        foreach (var cat in AchievementKinds.Categories)
        {
            var inCat = defs.Where(d => d.Category == cat).ToList();
            if (inCat.Count == 0) continue;
            v.AddChild(new Label { Text = L.T("ach_cat_" + cat), ThemeTypeVariation = "TitleLabel" });
            foreach (var d in inCat)
            {
                bool earned = book.Has(d.Id);
                var row = new VBoxContainer();
                string name = earned || !d.Hidden ? L.T(d.NameKey()) : L.T("ach_ui_hidden_name");
                row.AddChild(new Label { Text = (earned ? "[x] " : "[ ] ") + name, AutowrapMode = TextServer.AutowrapMode.WordSmart });
                row.AddChild(UiKit.Hint(earned || !d.Hidden ? L.T(d.TextKey()) : L.T("ach_ui_hidden_text"), true));
                if (earned)
                {
                    var u = book.Rows[d.Id];
                    row.AddChild(UiKit.Hint(L.F("ach_ui_earned", u.Day) + (u.Ironman ? "  -  " + L.T("ach_ui_ironman") : ""), true));
                }
                else row.AddChild(UiKit.Hint(L.T("ach_ui_locked"), true));
                v.AddChild(row);
            }
        }
        return scroll;
    }
}

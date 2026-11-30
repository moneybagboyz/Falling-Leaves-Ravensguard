using Godot;
using Ravensguard.Game.World;

namespace Ravensguard.Game.UI;

/// <summary>
/// P8-PP-1g: the wordmark of the approved logo (a raven, "Falling Leaves: Ravensguard" and leaves falling through it, 720 x 176) on the dark backdrop of the title and loading screens. It is the baked
/// <c>logo.dark.clear</c> sprite shown at its own size (a whole-number scale, nearest filter, so the pixels stay square) and takes the game's title text as its tooltip. The light version is for print and the store page only.
/// </summary>
public partial class LogoView : TextureRect
{
    public const string SpriteId = "logo.dark.clear";
    public const int W = 720, H = 176;

    public LogoView(string title)
    {
        Texture = ArtAtlas.Shared.Texture(SpriteId);
        StretchMode = StretchModeEnum.KeepAspectCentered;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        CustomMinimumSize = new Vector2(W, H);
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        TooltipText = title;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }
}

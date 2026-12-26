using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Screens;

namespace osaki.Game.Screens;

/// <summary>Base screen with the osaki background.</summary>
public abstract partial class OsakiScreen : Screen
{
    protected OsakiScreen()
    {
        AddInternal(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Colour = OsakiColours.Background
        });
    }
}

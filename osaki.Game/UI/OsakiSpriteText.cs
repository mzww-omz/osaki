using osu.Framework.Graphics.Sprites;
using osuTK.Graphics;

namespace osaki.Game.UI;

public partial class OsakiSpriteText : SpriteText
{
    public OsakiSpriteText(float size = 20, Color4? colour = null, bool centred = false)
    {
        Font = FontUsage.Default.With(size: size);
        Colour = colour ?? OsakiColours.Text;

        if (centred)
        {
            Anchor = osu.Framework.Graphics.Anchor.Centre;
            Origin = osu.Framework.Graphics.Anchor.Centre;
        }
    }
}

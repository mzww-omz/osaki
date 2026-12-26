using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osaki.Game.UI;

public partial class OsakiButton : BasicButton
{
    public OsakiButton(string text, System.Action action, float width = 260)
    {
        Text = text;
        Action = action;
        Size = new Vector2(width, 42);
        BackgroundColour = OsakiColours.Surface;
        HoverColour = OsakiColours.RingBright;
        FlashColour = OsakiColours.Accent;

        SpriteText.Font = osu.Framework.Graphics.Sprites.FontUsage.Default.With(size: 18);
        SpriteText.Colour = OsakiColours.Text;
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        // Thin geometric underline accent instead of rounded panels.
        Add(new osu.Framework.Graphics.Shapes.Box
        {
            RelativeSizeAxes = Axes.X,
            Height = 1,
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            Colour = OsakiColours.Ring
        });
    }
}

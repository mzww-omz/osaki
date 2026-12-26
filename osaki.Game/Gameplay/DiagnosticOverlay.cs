using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;

namespace osaki.Game.Gameplay;

/// <summary>
/// Toggleable diagnostic overlay (F3 during gameplay). Displays frame pacing, thread
/// performance, clock synchronization, paddle/note angles, judgement error, effect
/// counts and the active difficulty preset. Purely observational — never affects
/// gameplay or judgement.
/// </summary>
public partial class DiagnosticOverlay : CompositeDrawable
{
    private readonly OsakiSpriteText text;

    public DiagnosticOverlay()
    {
        RelativeSizeAxes = Axes.Both;
        Alpha = 0;

        var panel = new Container
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Position = new Vector2(24, 0),
            AutoSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = OsakiColours.Background,
                    Alpha = 0.82f
                },
                text = new OsakiSpriteText(13, OsakiColours.Text)
                {
                    Position = new Vector2(10, 8),
                    Font = osu.Framework.Graphics.Sprites.FontUsage.Default.With(size: 13, fixedWidth: true)
                }
            }
        };

        AddInternal(panel);
    }

    public bool Visible { get; private set; }

    public void Toggle()
    {
        Visible = !Visible;
        this.FadeTo(Visible ? 1f : 0f, 150);
    }

    public void SetVisible(bool visible)
    {
        Visible = visible;
        Alpha = visible ? 1f : 0f;
    }

    public void SetText(string value) => text.Text = value;
}

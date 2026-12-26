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
///
/// Note: framework SpriteText does not break lines on '\n', so lines are separate
/// text drawables in a vertical flow.
/// </summary>
public partial class DiagnosticOverlay : CompositeDrawable
{
    private readonly FillFlowContainer lines;

    public DiagnosticOverlay()
    {
        RelativeSizeAxes = Axes.Both;
        Alpha = 0;

        lines = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(0, 1)
        };

        AddInternal(new Container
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
                new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Position = new Vector2(10, 8),
                    Child = lines
                }
            }
        });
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

    public void SetText(string value)
    {
        var split = value.Split('\n');

        // Reuse line drawables where possible.
        while (lines.Count < split.Length)
        {
            lines.Add(new OsakiSpriteText(13, OsakiColours.Text)
            {
                Font = osu.Framework.Graphics.Sprites.FontUsage.Default.With(size: 13, fixedWidth: true)
            });
        }

        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].Alpha = i < split.Length ? 1 : 0;
            if (i < split.Length)
                ((OsakiSpriteText)lines[i]).Text = split[i];
        }
    }
}

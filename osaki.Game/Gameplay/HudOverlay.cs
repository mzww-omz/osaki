using osaki.Game.Core;
using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;

namespace osaki.Game.Gameplay;

/// <summary>
/// Screen-space HUD around the circular playfield:
/// upper left: title / artist / difficulty; upper right: score / accuracy;
/// bottom: song progress. Combo and judgement live inside the circle (playfield centre HUD).
/// </summary>
public partial class HudOverlay : CompositeDrawable
{
    private readonly OsakiSpriteText scoreText;
    private readonly OsakiSpriteText accuracyText;
    private readonly OsakiSpriteText timeCurrentText;
    private readonly OsakiSpriteText timeTotalText;
    private readonly Box progressFill;

    public HudOverlay(OsakiChart chart, bool visualizerMode)
    {
        RelativeSizeAxes = Axes.Both;

        AddInternal(new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Position = new Vector2(36, 28),
            Spacing = new Vector2(0, 2),
            Children = new Drawable[]
            {
                new OsakiSpriteText(22) { Text = chart.Title },
                new OsakiSpriteText(15, OsakiColours.TextDim) { Text = $"{chart.Artist}  •  {chart.DifficultyName}  •  {preset_name(chart)}" }
            }
        });

        scoreText = new OsakiSpriteText(30)
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(-36, 28),
            Text = visualizerMode ? "visualizer" : "0"
        };
        AddInternal(scoreText);

        accuracyText = new OsakiSpriteText(16, OsakiColours.TextDim)
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(-36, 64),
            Text = visualizerMode ? "no scores submitted" : "100.00%"
        };
        AddInternal(accuracyText);

        var progressBar = new Container
        {
            Anchor = Anchor.BottomCentre,
            Origin = Anchor.BottomCentre,
            RelativeSizeAxes = Axes.X,
            Width = 0.7f,
            Height = 2,
            Position = new Vector2(0, -46),
            Child = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = OsakiColours.Ring,
                Alpha = 0.6f
            }
        };
        AddInternal(progressBar);

        progressFill = new Box
        {
            RelativeSizeAxes = Axes.Y,
            Width = 0,
            Colour = OsakiColours.Accent
        };
        progressBar.Add(progressFill);

        timeCurrentText = new OsakiSpriteText(14, OsakiColours.TextDim)
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            Position = new Vector2(36, -28),
            Text = "00:00"
        };
        AddInternal(timeCurrentText);

        timeTotalText = new OsakiSpriteText(14, OsakiColours.TextDim)
        {
            Anchor = Anchor.BottomRight,
            Origin = Anchor.BottomRight,
            Position = new Vector2(-36, -28),
            Text = "00:00"
        };
        AddInternal(timeTotalText);
    }

    private static string preset_name(OsakiChart chart) => chart.DifficultyPreset;

    public void UpdateValues(long score, double accuracy, double currentTime, double totalTime, bool visualizerMode)
    {
        if (!visualizerMode)
        {
            scoreText.Text = score.ToString("N0");
            accuracyText.Text = $"{accuracy * 100:0.00}%";
        }

        timeCurrentText.Text = format_time(currentTime);
        timeTotalText.Text = format_time(totalTime);

        float progress = totalTime > 0 ? Math.Clamp((float)(currentTime / totalTime), 0f, 1f) : 0f;
        progressFill.ResizeWidthTo(progress, 80, Easing.OutQuad);
    }

    private static string format_time(double ms)
    {
        var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        return $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
    }
}

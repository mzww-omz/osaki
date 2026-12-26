using osaki.Game.Core;
using osaki.Game.Core.Import;
using osaki.Game.Gameplay;
using osaki.Game.UI;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osuTK;
using osuTK.Graphics;

namespace osaki.Game.Screens;

/// <summary>
/// The result screen: the visual climax of the song. The circular playfield transforms
/// into an accuracy ring, a large grade is revealed inside it, and the final statistics
/// animate into place. Original circular composition, not a statistics dashboard.
/// </summary>
public partial class ResultsScreen : OsakiScreen
{
    private readonly ImportedBeatmap beatmap;
    private readonly OsakiChart chart;
    private readonly DifficultyPreset preset;
    private readonly PlayResult result;
    private readonly bool isNewBest;
    private readonly ScoreEntry? best;

    [Resolved]
    private OsakiSession session { get; set; } = null!;

    [Resolved]
    private OsakiBeatmapLibrary library { get; set; } = null!;

    [Resolved]
    private GameHost host { get; set; } = null!;

    private TextureStore? artworkTextures;

    private readonly Container ringContainer = new Container
    {
        Anchor = Anchor.Centre,
        Origin = Anchor.Centre,
        Size = new Vector2(0),
        Position = new Vector2(0, -50)
    };

    public ResultsScreen(ImportedBeatmap beatmap, OsakiChart chart, DifficultyPreset preset, PlayResult result, bool isNewBest, ScoreEntry? best)
    {
        this.beatmap = beatmap;
        this.chart = chart;
        this.preset = preset;
        this.result = result;
        this.isNewBest = isNewBest;
        this.best = best;

        AddInternal(ringContainer);
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();

        float side = Math.Min(DrawWidth, DrawHeight);
        float radius = side * 0.25f;

        // 0. Locally imported beatmap artwork where available, with a restrained
        //    geometric fallback. Artwork is heavily dimmed so statistics stay readable.
        add_artwork(side);
        add_background_animation(side);

        // Song header.
        AddInternal(new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Position = new Vector2(0, 28),
            Children = new Drawable[]
            {
                new OsakiSpriteText(20, OsakiColours.Text, centred: true) { Text = chart.Title, Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                new OsakiSpriteText(14, OsakiColours.TextDim, centred: true) { Text = $"{chart.Artist}  •  {chart.DifficultyName}  •  {preset.Name}", Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre }
            }
        });

        // 1. The playfield ring, carried over from gameplay.
        var baseRing = ArcHelper.Ring(radius, 2, OsakiColours.Ring);
        ringContainer.Add(baseRing);

        // 2. Remaining gameplay particles collect into the centre.
        for (int i = 0; i < 12; i++)
        {
            float angle = i * 30f;
            var dot = ArcHelper.Disc(3, OsakiColours.Accent);
            dot.Position = Core.Angular.ToVector(angle, radius);
            dot.Alpha = 0.7f;
            ringContainer.Add(dot);

            dot.MoveTo(Vector2.Zero, 700 + i * 40, Easing.OutQuint)
               .FadeOut(700 + i * 40);
        }

        // 3. The ring transforms into an accuracy ring.
        var accuracyRing = ArcHelper.Arc(radius, 6, -90, 360, grade_colour(result.Grade), roundedCaps: true);
        accuracyRing.Progress = 0;
        ringContainer.Add(accuracyRing);

        Scheduler.AddDelayed(() =>
            accuracyRing.ProgressTo((float)result.Accuracy, 1400, Easing.OutQuint), 500);

        // 4. The grade is revealed inside the ring.
        var gradeText = new OsakiSpriteText(110, grade_colour(result.Grade), centred: true)
        {
            Text = result.Grade,
            Alpha = 0,
            Scale = new Vector2(0.6f),
            Position = new Vector2(0, -18)
        };
        ringContainer.Add(gradeText);

        var accuracyText = new OsakiSpriteText(24, OsakiColours.Text, centred: true)
        {
            Text = $"{result.Accuracy * 100:0.00}%",
            Alpha = 0,
            Position = new Vector2(0, 62)
        };
        ringContainer.Add(accuracyText);

        Scheduler.AddDelayed(() =>
        {
            gradeText.FadeIn(350).ScaleTo(1, 500, Easing.OutQuint);
            accuracyText.FadeIn(350);
        }, 1400);

        // 5. Final statistics animate into place around the ring.
        var stats = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.Centre,
            Origin = Anchor.TopCentre,
            Position = new Vector2(0, radius - 50 + 22),
            Spacing = new Vector2(0, 6),
            Children = new Drawable[]
            {
                stat_text($"SCORE  {result.Score:N0}", 26, OsakiColours.Text),
                stat_text($"MAX COMBO  {result.MaxCombo}", 18, OsakiColours.TextDim),
                stat_text($"PERFECT  {result.CountPerfect}     GOOD  {result.CountGood}     MISS  {result.CountMiss}", 18, OsakiColours.TextDim),
                stat_text(result.FullCombo ? "FULL COMBO" : $"{chart.Title} — {chart.DifficultyName}", 18, result.FullCombo ? OsakiColours.Perfect : OsakiColours.TextDim),
                stat_text(isNewBest ? "NEW PERSONAL BEST" : best != null ? $"BEST  {best.Score:N0}  ({best.Accuracy * 100:0.00}%)" : string.Empty, 18, OsakiColours.Accent)
            }
        };

        foreach (var child in stats.Children)
            child.Alpha = 0;

        AddInternal(stats);

        for (int i = 0; i < stats.Children.Count; i++)
        {
            var child = stats.Children[i];
            Scheduler.AddDelayed(() => child.FadeIn(300), 1800 + i * 160);
        }

        // 6. Actions.
        var buttons = new FillFlowContainer
        {
            Direction = FillDirection.Horizontal,
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.BottomCentre,
            Origin = Anchor.BottomCentre,
            Position = new Vector2(0, -24),
            Spacing = new Vector2(16, 0),
            Alpha = 0,
            Children = new Drawable[]
            {
                new OsakiButton("Retry", () =>
                {
                    session.RequestRetry(beatmap, preset, false);
                    this.Exit();
                }, 200),
                new OsakiButton("Song select", () => this.Exit(), 200)
            }
        };

        AddInternal(buttons);
        Scheduler.AddDelayed(() => buttons.FadeIn(400), 2600);
    }

    private void add_artwork(float side)
    {
        string? artworkPath = beatmap.BackgroundPath;
        if (artworkPath == null)
            return;

        try
        {
            var store = new StorageBackedResourceStore(library.GetBeatmapStorage(beatmap));
            artworkTextures = new TextureStore(host.Renderer, host.CreateTextureLoaderStore(store));

            var texture = artworkTextures.Get(beatmap.Data.BackgroundFile);
            if (texture == null)
                return;

            AddInternal(new Sprite
            {
                RelativeSizeAxes = Axes.Both,
                Texture = texture,
                Alpha = 0.16f,
                FillMode = FillMode.Fill
            });

            // Dark scrim keeps the composition readable over any artwork.
            AddInternal(new osu.Framework.Graphics.Shapes.Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = OsakiColours.Background,
                Alpha = 0.55f
            });
        }
        catch
        {
            artworkTextures?.Dispose();
            artworkTextures = null;
        }
    }

    /// <summary>Restrained geometric background: a slow counter-rotating faint ring.</summary>
    private void add_background_animation(float side)
    {
        var outerRing = ArcHelper.Ring(side * 0.42f, 1, OsakiColours.Ring);
        outerRing.Alpha = 0.35f;
        AddInternal(outerRing);

        var dashedRing = ArcHelper.Arc(side * 0.47f, 1, 0, 340, OsakiColours.RingBright);
        dashedRing.Alpha = 0.22f;
        AddInternal(dashedRing);

        // Continuous slow motion instead of a static backdrop.
        dashedRing.RotateTo(360, 60000, Easing.None).Loop();
        outerRing.RotateTo(-360, 90000, Easing.None).Loop();
    }

    protected override void Dispose(bool isDisposing)
    {
        base.Dispose(isDisposing);
        artworkTextures?.Dispose();
    }

    private static OsakiSpriteText stat_text(string text, float size, Color4 colour) => new OsakiSpriteText(size, colour, centred: true)
    {
        Text = text,
        Anchor = Anchor.TopCentre,
        Origin = Anchor.TopCentre
    };

    private static Color4 grade_colour(string grade) => grade switch
    {
        "SS" or "S" => OsakiColours.Perfect,
        "A" => OsakiColours.Accent,
        "B" => OsakiColours.Good,
        _ => OsakiColours.TextDim
    };
}

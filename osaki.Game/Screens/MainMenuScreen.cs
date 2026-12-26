using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osuTK;

namespace osaki.Game.Screens;

public partial class MainMenuScreen : OsakiScreen
{
    public MainMenuScreen()
    {
        var content = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Spacing = new Vector2(0, 14),
            Children = new Drawable[]
            {
                new OsakiSpriteText(64, OsakiColours.Text, centred: true)
                {
                    Text = "osaki",
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                },
                new OsakiSpriteText(18, OsakiColours.TextDim, centred: true)
                {
                    Text = "music, made playable.",
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Bottom = 30 }
                },
                new OsakiButton("Play", () => this.Push(new SongSelectScreen()))
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                },
                new OsakiButton("Visualizer mode", () => this.Push(new SongSelectScreen(visualizerMode: true)))
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                },
                new OsakiButton("Import beatmaps", () => this.Push(new ImportScreen()))
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                },
                new OsakiButton("Settings", () => this.Push(new SettingsScreen()))
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                },
                new OsakiButton("Exit", () => Game.Exit())
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                }
            }
        };

        AddInternal(content);
    }
}

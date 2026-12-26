using osaki.Game.UI;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Screens;
using osuTK;

namespace osaki.Game.Screens;

public partial class ImportScreen : OsakiScreen
{
    private readonly string? importedNotice;
    private OsakiSpriteText statusText = null!;
    private BasicTextBox pathBox = null!;

    [Resolved]
    private OsakiBeatmapLibrary beatmaps { get; set; } = null!;

    public ImportScreen(string? importedNotice = null)
    {
        this.importedNotice = importedNotice;

        AddInternal(new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Spacing = new Vector2(0, 16),
            Children = new Drawable[]
            {
                new OsakiSpriteText(32, centred: true) { Text = "Import beatmaps", Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                new OsakiSpriteText(16, OsakiColours.TextDim, centred: true)
                {
                    Text = "Drop a .osu or .osz file anywhere on the window, or paste a path below.",
                    Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre
                },
                new OsakiSpriteText(16, OsakiColours.TextDim, centred: true)
                {
                    Text = "Only local files you provide are read. Nothing is downloaded.",
                    Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Bottom = 10 }
                },
                pathBox = new BasicTextBox
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.6f,
                    Height = 40,
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    PlaceholderText = "/path/to/beatmap.osz"
                },
                new OsakiButton("Import from path", import_from_path)
                {
                    Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre
                },
                statusText = new OsakiSpriteText(16, OsakiColours.Accent, centred: true)
                {
                    Text = importedNotice ?? string.Empty,
                    Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre
                },
                new OsakiButton("Back", () => this.Exit())
                {
                    Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Top = 20 }
                }
            }
        });
    }

    private void import_from_path()
    {
        string path = pathBox.Current.Value.Trim();
        if (path.Length == 0)
        {
            statusText.Text = "Enter a path first.";
            return;
        }

        try
        {
            var imported = beatmaps.Import(path);
            statusText.Text = $"Imported: {imported.Data.Title} — {imported.Data.Artist} [{imported.Data.Version}]";
        }
        catch (Exception e)
        {
            statusText.Text = $"Import failed: {e.Message}";
        }
    }
}

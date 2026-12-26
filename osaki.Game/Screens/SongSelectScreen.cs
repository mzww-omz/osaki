using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.Core.Import;
using osaki.Game.UI;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Screens;
using osuTK;

namespace osaki.Game.Screens;

public partial class SongSelectScreen : OsakiScreen
{
    private readonly bool visualizerMode;
    private readonly FillFlowContainer beatmapList = null!;
    private readonly OsakiSpriteText selectionText = null!;
    private readonly FillFlowContainer difficultyRow = null!;

    private readonly BasicTextBox searchBox;
    private ImportedBeatmap? selected;
    private DifficultyPreset preset = DifficultyPresets.Normal;
    private string searchTerm = string.Empty;

    [Resolved]
    private OsakiBeatmapLibrary beatmaps { get; set; } = null!;

    [Resolved]
    private OsakiConfigManager config { get; set; } = null!;

    [Resolved]
    private OsakiSession session { get; set; } = null!;

    public SongSelectScreen(bool visualizerMode = false)
    {
        this.visualizerMode = visualizerMode;
        preset = DifficultyPresets.ByName(config.Get<string>(OsakiSetting.PreferredDifficulty));

        AddInternal(new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            ColumnDimensions = new[] { new Dimension(GridSizeMode.Relative, 0.6f), new Dimension(GridSizeMode.Relative, 0.4f) },
            Content = new[]
            {
                new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding(40),
                        Children = new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                Direction = FillDirection.Vertical,
                                RelativeSizeAxes = Axes.Both,
                                Spacing = new Vector2(0, 12),
                                Children = new Drawable[]
                                {
                                    new OsakiSpriteText(28) { Text = visualizerMode ? "Visualizer — select a song" : "Select a beatmap" },
                                    searchBox = new BasicTextBox
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Height = 36,
                                        PlaceholderText = "Search..."
                                    },
                                    beatmapList = new FillFlowContainer
                                    {
                                        Direction = FillDirection.Vertical,
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Spacing = new Vector2(0, 6)
                                    }
                                }
                            }
                        }
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding(40),
                        Children = new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                Direction = FillDirection.Vertical,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Spacing = new Vector2(0, 14),
                                Children = new Drawable[]
                                {
                                    selectionText = new OsakiSpriteText(20, OsakiColours.TextDim) { Text = "No beatmap selected." },
                                    new OsakiSpriteText(16, OsakiColours.TextDim) { Text = "Difficulty" },
                                    difficultyRow = new FillFlowContainer
                                    {
                                        Direction = FillDirection.Horizontal,
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Spacing = new Vector2(8, 0)
                                    },
                                    new OsakiButton(visualizerMode ? "Watch" : "Play", start)
                                    {
                                        Width = 200
                                    },
                                    new OsakiButton("Import more", () => this.Push(new ImportScreen()))
                                    {
                                        Width = 200
                                    },
                                    new OsakiButton("Back", () => this.Exit())
                                    {
                                        Width = 200
                                    }
                                }
                            }
                        }
                    }
                }
            }
        });
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        searchBox.OnCommit += (sender, _) =>
        {
            searchTerm = sender.Current.Value;
            refill_list();
        };
        refill_list();
        refill_difficulties();
    }

    public override void OnResuming(ScreenTransitionEvent e)
    {
        base.OnResuming(e);

        // Retry flows (from results or the pause menu) land back here and relaunch directly.
        if (session.RetryRequested && session.LastBeatmap != null)
        {
            session.RetryRequested = false;
            refill_list();
            this.Push(new PlayerScreen(session.LastBeatmap, session.LastPreset, session.LastVisualizerMode));
        }
    }

    private void refill_list()
    {
        beatmapList.Clear();

        var filtered = beatmaps.Beatmaps
            .Where(b => searchTerm.Length == 0 ||
                        b.Data.Title.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                        b.Data.Artist.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (filtered.Count == 0)
        {
            beatmapList.Add(new OsakiSpriteText(16, OsakiColours.TextDim)
            {
                Text = beatmaps.Beatmaps.Count == 0
                    ? "No beatmaps imported yet. Use Import to add local .osu / .osz files."
                    : "No beatmaps match your search."
            });
            return;
        }

        foreach (var beatmap in filtered)
        {
            var button = new OsakiButton($"{beatmap.Data.Title} — {beatmap.Data.Artist}  [{beatmap.Data.Version}]  ({beatmap.Data.Ruleset})", () => select(beatmap), 700)
            {
                RelativeSizeAxes = Axes.X,
                Width = 1f
            };

            if (selected?.Id == beatmap.Id)
                button.BackgroundColour = OsakiColours.RingBright;

            beatmapList.Add(button);
        }
    }

    private void refill_difficulties()
    {
        difficultyRow.Clear();

        foreach (var p in DifficultyPresets.All)
        {
            var button = new OsakiButton(p.Name, () =>
            {
                preset = p;
                config.SetValue(OsakiSetting.PreferredDifficulty, p.Name);
                refill_difficulties();
            }, 110);

            if (p.Name == preset.Name)
                button.BackgroundColour = OsakiColours.RingBright;

            difficultyRow.Add(button);
        }
    }

    private void select(ImportedBeatmap beatmap)
    {
        selected = beatmap;
        selectionText.Text = $"{beatmap.Data.Title}\n{beatmap.Data.Artist}\n{beatmap.Data.Version} • {beatmap.Data.Ruleset}";
        refill_list();
    }

    private void start()
    {
        if (selected == null)
        {
            selectionText.Text = "Select a beatmap first.";
            return;
        }

        session.LastBeatmap = selected;
        session.LastPreset = preset;
        session.LastVisualizerMode = visualizerMode;

        this.Push(new PlayerScreen(selected, preset, visualizerMode));
    }
}

using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.UI;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Screens;
using osuTK;

namespace osaki.Game.Screens;

public partial class SettingsScreen : OsakiScreen
{
    [Resolved]
    private OsakiConfigManager config { get; set; } = null!;

    private static BasicSliderBar<double> styled_slider(osu.Framework.Bindables.Bindable<double> bindable) => new BasicSliderBar<double>
    {
        RelativeSizeAxes = Axes.X,
        Height = 24,
        Current = bindable,
        BackgroundColour = OsakiColours.Ring,
        SelectionColour = OsakiColours.Accent
    };

    protected override void LoadComplete()
    {
        base.LoadComplete();

        AddInternal(new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Spacing = new Vector2(0, 18),
            Width = 0.5f,
            Children = new Drawable[]
            {
                new OsakiSpriteText(32, centred: true) { Text = "Settings", Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Margin = new MarginPadding { Bottom = 10 } },

                new OsakiSpriteText(16, OsakiColours.TextDim) { Text = "Keyboard rotation speed (degrees/second)" },
                styled_slider(config.GetBindable<double>(OsakiSetting.KeyboardSpeed)),

                new OsakiSpriteText(16, OsakiColours.TextDim) { Text = "Music volume" },
                styled_slider(config.GetBindable<double>(OsakiSetting.TrackVolume)),

                new BasicCheckbox
                {
                    LabelText = "Reduced effects",
                    Current = config.GetBindable<bool>(OsakiSetting.ReducedEffects)
                },
                new BasicCheckbox
                {
                    LabelText = "Reduced flashing",
                    Current = config.GetBindable<bool>(OsakiSetting.ReducedFlashing)
                },

                new OsakiSpriteText(16, OsakiColours.TextDim) { Text = "Visual preset", Margin = new MarginPadding { Top = 10 } },
                new FillFlowContainer
                {
                    Direction = FillDirection.Horizontal,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Spacing = new Vector2(10, 0),
                    Children = Enum.GetValues<VisualPreset>().Select(v => new OsakiButton(v.ToString(), () => config.SetValue(OsakiSetting.VisualPreset, v.ToString()), 120)
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft
                    }).ToArray()
                },

                new OsakiSpriteText(16, OsakiColours.TextDim) { Text = "Preferred difficulty", Margin = new MarginPadding { Top = 10 } },
                new FillFlowContainer
                {
                    Direction = FillDirection.Horizontal,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Spacing = new Vector2(10, 0),
                    Children = DifficultyPresets.All.Select(p => new OsakiButton(p.Name, () => config.SetValue(OsakiSetting.PreferredDifficulty, p.Name), 120)
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft
                    }).ToArray()
                },

                new OsakiButton("Back", () => this.Exit())
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Top = 24 }
                }
            }
        });
    }
}

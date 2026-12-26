using osaki.Game.Configuration;

namespace osaki.Game.Gameplay;

/// <summary>
/// Maps a visual preset to concrete effect parameters. All presets share identical
/// gameplay mechanics and judgement — only presentation intensity changes.
/// Reduced-effects and reduced-flashing settings scale these down further.
/// </summary>
public readonly record struct VisualEffectSettings(
    int SpectrumBars,
    float SpectrumHeightScale,
    bool RipplesEnabled,
    float RippleThreshold,
    double RippleCooldownMs,
    float ParticleScale,
    bool PaddleTrailEnabled,
    float BeatFlashAlpha,
    bool ArcFlashesEnabled);

public static class VisualPresets
{
    public static VisualEffectSettings For(VisualPreset preset, bool reducedEffects, bool reducedFlashing)
    {
        VisualEffectSettings s = preset switch
        {
            VisualPreset.Minimal => new VisualEffectSettings(
                SpectrumBars: 32, SpectrumHeightScale: 0.5f,
                RipplesEnabled: false, RippleThreshold: 1f, RippleCooldownMs: 0,
                ParticleScale: 0.5f, PaddleTrailEnabled: false,
                BeatFlashAlpha: 0f, ArcFlashesEnabled: false),

            VisualPreset.Immersive => new VisualEffectSettings(
                SpectrumBars: 64, SpectrumHeightScale: 1.4f,
                RipplesEnabled: true, RippleThreshold: 0.22f, RippleCooldownMs: 180,
                ParticleScale: 1.5f, PaddleTrailEnabled: true,
                BeatFlashAlpha: 0.38f, ArcFlashesEnabled: true),

            _ => new VisualEffectSettings( // Reactive (default)
                SpectrumBars: 64, SpectrumHeightScale: 1f,
                RipplesEnabled: true, RippleThreshold: 0.30f, RippleCooldownMs: 240,
                ParticleScale: 1f, PaddleTrailEnabled: true,
                BeatFlashAlpha: 0.28f, ArcFlashesEnabled: true)
        };

        if (reducedEffects)
        {
            s = s with
            {
                SpectrumBars = Math.Max(16, s.SpectrumBars / 2),
                SpectrumHeightScale = s.SpectrumHeightScale * 0.6f,
                RipplesEnabled = false,
                ParticleScale = s.ParticleScale * 0.5f,
                PaddleTrailEnabled = false,
                ArcFlashesEnabled = false
            };
        }

        if (reducedFlashing)
            s = s with { BeatFlashAlpha = 0f };

        return s;
    }
}

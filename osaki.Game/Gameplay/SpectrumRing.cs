using osaki.Game.UI;
using osu.Framework.Audio.Track;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;

namespace osaki.Game.Gameplay;

/// <summary>
/// Circular audio spectrum: bars arranged around the playfield, driven by the
/// track's real FFT amplitude data. Falls back to a gentle idle wave when no
/// audio analysis is available (e.g. silent charts).
/// </summary>
public partial class SpectrumRing : CompositeDrawable
{
    private const int bar_count = 64;

    private readonly Box[] bars = new Box[bar_count];
    private readonly float[] smoothed = new float[bar_count];

    private Track? track;
    private float radius = 100;
    private int activeBarCount = bar_count;
    private float heightScale = 1f;

    public SpectrumRing()
    {
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(0);

        for (int i = 0; i < bar_count; i++)
        {
            bars[i] = new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(4, 3),
                Colour = OsakiColours.Accent,
                Alpha = 0.8f
            };
            AddInternal(bars[i]);
        }
    }

    public void SetTrack(Track? value) => track = value;

    public void ApplySettings(VisualEffectSettings settings)
    {
        activeBarCount = Math.Clamp(settings.SpectrumBars, 8, bar_count);
        heightScale = settings.SpectrumHeightScale;
    }

    public void UpdateGeometry(double gameTime, float spectrumRadius)
    {
        radius = spectrumRadius;

        ReadOnlyMemory<float> amplitudes = track?.CurrentAmplitudes.FrequencyAmplitudes ?? ReadOnlyMemory<float>.Empty;
        bool hasAudio = amplitudes.Length >= bar_count;

        int activeBars = activeBarCount;

        for (int i = 0; i < bar_count; i++)
        {
            var bar = bars[i];

            if (i >= activeBars)
            {
                bar.Alpha = 0;
                continue;
            }

            float target;
            if (hasAudio)
            {
                // Log-ish distribution over the lower half of the spectrum where musical energy lives.
                int bin = (int)(2 * Math.Pow(2, i * 5.0 / bar_count));
                bin = Math.Clamp(bin, 0, amplitudes.Length - 1);
                target = Math.Clamp(amplitudes.Span[bin] * 3.5f, 0f, 1f);
            }
            else
            {
                // Idle wave so the ring breathes during silence.
                target = 0.15f + 0.1f * MathF.Sin((float)gameTime / 900f + i * 0.4f);
            }

            // Fast attack, slow decay for smooth motion.
            smoothed[i] = target > smoothed[i]
                ? smoothed[i] + (target - smoothed[i]) * 0.5f
                : smoothed[i] + (target - smoothed[i]) * 0.12f;

            float height = 4 + smoothed[i] * 34f * heightScale;
            float angle = i * 360f / activeBars;

            bar.Alpha = 0.25f + smoothed[i] * 0.6f;
            bar.Size = new Vector2(height, 3);
            bar.Rotation = angle;
            bar.Position = Core.Angular.ToVector(angle, radius + height / 2f);
        }
    }
}

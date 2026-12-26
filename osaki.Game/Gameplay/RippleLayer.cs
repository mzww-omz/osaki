using osaki.Game.Core;
using osaki.Game.UI;
using osu.Framework.Audio.Track;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace osaki.Game.Gameplay;

/// <summary>
/// Bass-reactive radial ripples and beat-synchronised pulse events.
/// Ripples expand outward from the judgement ring and fade; beats raise <see cref="OnBeat"/>
/// so the playfield can flash the ring in time with the music.
/// </summary>
public partial class RippleLayer : CompositeDrawable
{
    private sealed class Ripple
    {
        public required CircularProgress Ring { get; init; }
        public double BirthTime { get; init; }
        public float StartRadius { get; init; }
    }

    private readonly List<Ripple> ripples = new List<Ripple>();

    private Track? track;
    private double lastRippleTime = -1000;
    private int lastBeatIndex = -1;
    private bool ripplesEnabled = true;
    private float rippleThreshold = 0.30f;
    private double rippleCooldown = 240;

    /// <summary>Live ripple count for the diagnostic overlay.</summary>
    public int RippleCount => ripples.Count;

    /// <summary>Raised when the audio time crosses a beat from the chart's timing points.</summary>
    public event Action? OnBeat;

    public RippleLayer()
    {
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(0);
    }

    public void SetTrack(Track? value) => track = value;

    public void ApplySettings(VisualEffectSettings settings)
    {
        ripplesEnabled = settings.RipplesEnabled;
        rippleThreshold = settings.RippleThreshold;
        rippleCooldown = settings.RippleCooldownMs;
    }

    public void UpdateGeometry(double gameTime, float ringRadius, IReadOnlyList<(double Time, double BeatLength)> beatTimes)
    {
        spawn_bass_ripples(gameTime, ringRadius);
        update_ripples(gameTime);
        check_beats(gameTime, beatTimes);
    }

    private void spawn_bass_ripples(double gameTime, float ringRadius)
    {
        if (!ripplesEnabled)
            return;

        ReadOnlyMemory<float> amplitudes = track?.CurrentAmplitudes.FrequencyAmplitudes ?? ReadOnlyMemory<float>.Empty;
        if (amplitudes.Length < 8)
            return;

        float bass = 0;
        for (int i = 0; i < 8; i++)
            bass += amplitudes.Span[i];
        bass /= 8f;

        if (bass > rippleThreshold && gameTime - lastRippleTime > rippleCooldown)
        {
            lastRippleTime = gameTime;

            var ring = ArcHelper.Ring(ringRadius, 2, OsakiColours.Accent);
            ring.Alpha = 0.35f;
            AddInternal(ring);

            ripples.Add(new Ripple { Ring = ring, BirthTime = gameTime, StartRadius = ringRadius });
        }
    }

    private void update_ripples(double gameTime)
    {
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            var ripple = ripples[i];
            float age = (float)(gameTime - ripple.BirthTime);

            if (age > 700)
            {
                ripples.RemoveAt(i);
                ripple.Ring.RemoveAndDisposeImmediately();
                continue;
            }

            float radius = ripple.StartRadius + age * 0.09f;
            float outer = radius + 1;
            ripple.Ring.Size = new Vector2(outer * 2);
            ripple.Ring.InnerRadius = Math.Clamp(2f / outer, 0.001f, 1f);
            ripple.Ring.Alpha = 0.35f * (1f - age / 700f);
        }
    }

    private void check_beats(double gameTime, IReadOnlyList<(double Time, double BeatLength)> beatTimes)
    {
        if (beatTimes.Count == 0)
            return;

        int index = -1;
        for (int i = 0; i < beatTimes.Count; i++)
        {
            if (beatTimes[i].Time > gameTime)
                break;
            index = i;
        }

        if (index > lastBeatIndex && lastBeatIndex >= 0)
            OnBeat?.Invoke();

        lastBeatIndex = index;
    }
}

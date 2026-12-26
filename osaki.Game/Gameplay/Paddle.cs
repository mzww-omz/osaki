using osaki.Game.Core;
using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace osaki.Game.Gameplay;

/// <summary>
/// The player-controlled paddle: an arc segment riding the judgement ring,
/// with a fading motion trail (disabled by reduced-effects).
/// </summary>
public partial class Paddle : CompositeDrawable
{
    private const int trail_length = 8;
    private const double trail_duration = 220;

    private readonly CircularProgress arc;
    private readonly CircularProgress[] trailArcs;
    private readonly Queue<(double Time, float Angle)> history = new Queue<(double, float)>();

    private readonly float halfWidth;
    private float ringRadius = 100;
    private bool trailEnabled = true;

    /// <summary>Current paddle centre angle in degrees (clockwise from +X).</summary>
    public float Angle { get; set; }

    public Paddle(float halfWidthDegrees)
    {
        halfWidth = halfWidthDegrees;
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(0);

        arc = ArcHelper.Arc(100, 6, 0, halfWidth * 2, OsakiColours.Paddle, roundedCaps: true);
        AddInternal(arc);

        trailArcs = new CircularProgress[trail_length];
        for (int i = 0; i < trail_length; i++)
        {
            trailArcs[i] = ArcHelper.Arc(100, 4, 0, halfWidth * 2, OsakiColours.Accent, roundedCaps: true);
            trailArcs[i].Alpha = 0;
            AddInternal(trailArcs[i]);
        }
    }

    public void ApplySettings(VisualEffectSettings settings) => trailEnabled = settings.PaddleTrailEnabled;

    public void UpdateGeometry(double gameTime, float judgementRingRadius)
    {
        ringRadius = judgementRingRadius;
        Angle = Angular.Wrap360(Angle);

        float outer = ringRadius + 3;
        arc.Size = new Vector2(outer * 2);
        arc.InnerRadius = Math.Clamp(6f / outer, 0.001f, 1f);
        arc.Rotation = Angle - halfWidth + 90;
        arc.Progress = Math.Clamp(halfWidth * 2 / 360f, 0.001f, 1f);

        history.Enqueue((gameTime, Angle));
        while (history.Count > 0 && gameTime - history.Peek().Time > trail_duration)
            history.Dequeue();

        var samples = history.ToArray();
        for (int i = 0; i < trail_length; i++)
        {
            var trailArc = trailArcs[i];

            if (!trailEnabled || samples.Length < 2)
            {
                trailArc.Alpha = 0;
                continue;
            }

            int sampleIndex = Math.Min(samples.Length - 1, (i + 1) * samples.Length / (trail_length + 1));
            var (time, angle) = samples[sampleIndex];
            float age = (float)(gameTime - time);

            trailArc.Size = new Vector2(outer * 2);
            trailArc.InnerRadius = Math.Clamp(4f / outer, 0.001f, 1f);
            trailArc.Rotation = angle - halfWidth + 90;
            trailArc.Progress = Math.Clamp(halfWidth * 2 / 360f, 0.001f, 1f);
            trailArc.Alpha = Math.Clamp(1f - age / (float)trail_duration, 0f, 1f) * 0.25f * (1f - i / (float)trail_length);
        }
    }
}

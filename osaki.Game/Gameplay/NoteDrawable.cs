using osaki.Game.Core;
using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osaki.Game.Gameplay;

/// <summary>
/// The visual representation of a single chart event. Each note type is distinguished
/// by geometry, motion and behaviour, not only colour:
///  - Pulse:  filled dot travelling outward, with a spawn fade and a short impact pop.
///  - Stream: smaller dot with a two-segment comet tail; grouped runs read as a flow.
///  - Ribbon: luminous arc on the ring with a travelling head; the arc tints live with
///            tracking coverage (cyan on track, amber drifting, red off track).
///  - Burst:  rotated diamond with an outer ring, scaled by strength.
///  - Spin:   orbiting chevrons whose direction follows the paddle, plus a progress arc.
///  - Echo:   dot with a concentric ring; chain secondaries are smaller dots.
/// </summary>
public partial class NoteDrawable : CompositeDrawable
{
    public readonly OsakiEvent Event;
    public readonly bool IsChainElement;

    private readonly Container body;
    private readonly Drawable mainVisual = null!;
    private readonly Drawable? trailDot;
    private readonly Drawable? trailDotFar;
    private readonly CircularProgress? ribbonArc;
    private readonly Drawable? headMarker;
    private readonly Container? spinOrbit;
    private readonly CircularProgress? spinProgressArc;

    private double gameTime;
    private float ringRadius;
    private bool judgementApplied;

    public double ExpiresAt { get; private set; }

    public NoteDrawable(OsakiEvent ev, float approachDuration, bool isChainElement = false)
    {
        Event = ev;
        IsChainElement = isChainElement;
        ExpiresAt = ev.EndTime + 800;

        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(0);

        body = new Container { Anchor = Anchor.Centre, Origin = Anchor.Centre, Size = new Vector2(0) };
        AddInternal(body);

        switch (ev.Type)
        {
            case NoteType.Pulse:
                mainVisual = ArcHelper.Disc(isChainElement ? 5 : 9, IsChainElement ? OsakiColours.Echo : OsakiColours.Pulse);
                body.Add(mainVisual);
                break;

            case NoteType.Stream:
                mainVisual = ArcHelper.Disc(6, OsakiColours.Stream);
                body.Add(mainVisual);

                // Two-segment comet tail pointing inward (notes travel outward).
                trailDot = ArcHelper.Disc(3.5f, OsakiColours.Stream);
                trailDot.Alpha = 0.55f;
                body.Add(trailDot);

                trailDotFar = ArcHelper.Disc(2f, OsakiColours.Stream);
                trailDotFar.Alpha = 0.28f;
                body.Add(trailDotFar);
                break;

            case NoteType.Burst:
            {
                float size = 14 + 8 * Math.Clamp(ev.Strength, 0.5f, 2f);
                var diamond = new Box
                {
                    Size = new Vector2(size),
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Rotation = 45,
                    Colour = OsakiColours.Burst
                };
                mainVisual = diamond;
                body.Add(diamond);
                body.Add(ArcHelper.Ring(size * 0.9f, 2, OsakiColours.Burst));
                break;
            }

            case NoteType.Echo:
                mainVisual = ArcHelper.Disc(isChainElement ? 5 : 9, OsakiColours.Echo);
                body.Add(mainVisual);
                if (!isChainElement)
                    body.Add(ArcHelper.Ring(15, 2, OsakiColours.Echo));
                break;

            case NoteType.Ribbon:
            {
                // Ring-mode note: the drawable sits at the playfield centre.
                float sweep = Angular.Delta(ev.Angle, ev.EndAngle);
                ribbonArc = ArcHelper.SignedArc(100, 5, ev.Angle, sweep, OsakiColours.Ribbon, roundedCaps: true);
                ribbonArc.Alpha = 0.55f;
                AddInternal(ribbonArc);

                headMarker = ArcHelper.Disc(7, OsakiColours.Ribbon);
                AddInternal(headMarker);
                mainVisual = headMarker;
                break;
            }

            case NoteType.Spin:
            {
                spinOrbit = new Container { Anchor = Anchor.Centre, Origin = Anchor.Centre, Size = new Vector2(0) };
                for (int i = 0; i < 4; i++)
                {
                    spinOrbit.Add(new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(0),
                        Child = new Box
                        {
                            Size = new Vector2(14, 3),
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Colour = OsakiColours.Spin
                        }
                    });
                }

                AddInternal(spinOrbit);

                // Completion progress arc, drawn just inside the judgement ring.
                spinProgressArc = ArcHelper.Arc(100, 4, -90, 360, OsakiColours.Spin, roundedCaps: true);
                spinProgressArc.Alpha = 0.8f;
                spinProgressArc.Progress = 0;
                AddInternal(spinProgressArc);

                mainVisual = spinOrbit;
                break;
            }
        }
    }

    /// <summary>
    /// Recompute geometry for the current audio time. Called every frame by the playfield.
    /// Positions are offsets from the playfield centre (this drawable is centre-anchored).
    /// </summary>
    public void UpdateGeometry(double time, float judgementRingRadius, float approach, float paddleAngle, float spinProgress, float spinDirection)
    {
        gameTime = time;
        ringRadius = judgementRingRadius;

        switch (Event.Type)
        {
            case NoteType.Ribbon:
                update_ribbon(approach, paddleAngle);
                break;

            case NoteType.Spin:
                update_spin(spinProgress, spinDirection);
                break;

            default:
                update_travelling(approach);
                break;
        }
    }

    private void update_travelling(float approach)
    {
        double spawnTime = Event.Time - approach;
        float t = approach > 0 ? (float)((gameTime - spawnTime) / approach) : 1f;
        t = Math.Clamp(t, 0f, 1f);

        // Notes emerge from just outside the centre HUD and travel outward to the ring.
        float minRadius = ringRadius * 0.16f;
        float radius = Math.Max(minRadius, ringRadius * t);

        Position = Angular.ToVector(Event.Angle, radius);

        if (trailDot != null)
            trailDot.Position = -Angular.ToVector(Event.Angle, 13);
        if (trailDotFar != null)
            trailDotFar.Position = -Angular.ToVector(Event.Angle, 22);

        if (judgementApplied)
            return;

        // Spawn fade + scale-in over the first 150ms of the approach: continuous motion
        // instead of notes popping into existence.
        float spawnFade = Math.Clamp((float)(gameTime - spawnTime) / 150f, 0f, 1f);
        if (spawnFade < 1f)
            body.Scale = new Vector2(0.6f + 0.4f * spawnFade);

        float alpha = spawnFade;
        if (gameTime > Event.Time)
            alpha = Math.Min(alpha, Math.Clamp(1f - (float)(gameTime - Event.Time) / 300f, 0f, 1f));

        Alpha = alpha;
    }

    private void update_ribbon(float approach, float paddleAngle)
    {
        Position = Vector2.Zero;

        double appearTime = Event.Time - Math.Min(approach, 600);
        double disappearTime = Event.Time + Event.Duration + 400;

        if (gameTime < appearTime || gameTime > disappearTime)
        {
            Alpha = 0;
            return;
        }

        Alpha = gameTime < Event.Time
            ? Math.Clamp((float)(gameTime - appearTime) / 300f, 0f, 1f)
            : 1f;

        float progress = Event.Duration > 0 ? Math.Clamp((float)((gameTime - Event.Time) / Event.Duration), 0f, 1f) : 1f;
        float ribbonAngle = Angular.Lerp(Event.Angle, Event.EndAngle, progress);

        if (ribbonArc != null)
        {
            float outer = ringRadius + 2.5f;
            ribbonArc.Size = new Vector2(outer * 2);
            ribbonArc.InnerRadius = Math.Clamp(5f / outer, 0.001f, 1f);

            // Live tracking tint: the ribbon reacts to how well the paddle is following it.
            if (gameTime >= Event.Time && gameTime <= Event.Time + Event.Duration && !judgementApplied)
            {
                float error = Angular.Distance(paddleAngle, ribbonAngle);
                const float tolerance = 22f; // visual only; judgement uses the preset tolerance
                ribbonArc.Colour = error <= tolerance * 0.5f ? OsakiColours.Perfect
                    : error <= tolerance ? OsakiColours.Good
                    : OsakiColours.Miss;
                ribbonArc.Alpha = error <= tolerance ? 0.85f : 0.4f;
            }
        }

        if (headMarker != null)
        {
            headMarker.Position = Angular.ToVector(ribbonAngle, ringRadius);
            headMarker.Alpha = gameTime >= Event.Time - 100 && gameTime <= Event.Time + Event.Duration + 100 ? 1f : 0.35f;
        }
    }

    private void update_spin(float spinProgress, float spinDirection)
    {
        Position = Vector2.Zero;

        double appearTime = Event.Time - 500;
        double disappearTime = Event.Time + Event.Duration + 400;

        if (gameTime < appearTime || gameTime > disappearTime)
        {
            Alpha = 0;
            return;
        }

        Alpha = 1f;

        if (spinOrbit != null)
        {
            // Chevrons orbit in the direction the paddle is actually moving.
            spinOrbit.Rotation = spinDirection * (float)(gameTime - Event.Time) * 0.12f;

            for (int i = 0; i < spinOrbit.Children.Count; i++)
            {
                var chevron = spinOrbit.Children[i];
                float baseAngle = i * 90f;
                chevron.Position = Angular.ToVector(baseAngle, ringRadius);
                chevron.Rotation = baseAngle + 90;
            }
        }

        if (spinProgressArc != null)
        {
            float outer = ringRadius - 6f;
            spinProgressArc.Size = new Vector2(outer * 2);
            spinProgressArc.InnerRadius = Math.Clamp(4f / outer, 0.001f, 1f);
            spinProgressArc.Progress = Math.Clamp(spinProgress, 0.001f, 1f);
            spinProgressArc.Alpha = gameTime >= Event.Time - 200 && gameTime <= Event.Time + Event.Duration + 200 ? 0.8f : 0f;
        }
    }

    /// <summary>Apply a judgement result: pop + fade for hits, dim red fade for misses.</summary>
    public void ApplyJudgement(JudgedEvent judged)
    {
        judgementApplied = true;

        Color4 flash = judged.Judgement switch
        {
            Judgement.Perfect => OsakiColours.Perfect,
            Judgement.Good => OsakiColours.Good,
            _ => OsakiColours.Miss
        };

        mainVisual.FadeColour(flash, 80);

        if (judged.Judgement == Judgement.Miss)
        {
            this.FadeTo(0.25f, 120).Then().FadeOut(240);
        }
        else
        {
            // Short, responsive impact pop.
            body.ScaleTo(1.35f, 90, Easing.OutQuad).Then().ScaleTo(1f, 120);
            this.FadeOut(180);
        }

        if (ribbonArc != null)
            ribbonArc.FadeColour(flash, 100).FadeOut(300);

        if (spinProgressArc != null)
            spinProgressArc.FadeColour(flash, 100).FadeOut(300);

        ExpiresAt = Math.Min(ExpiresAt, gameTime + 600);
    }

    public bool Expired(double time) => time > ExpiresAt;
}

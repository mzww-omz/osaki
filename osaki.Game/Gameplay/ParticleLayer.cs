using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osaki.Game.Gameplay;

/// <summary>
/// Hit particles, burst shockwaves, arc flashes and echo cascades. Purely visual;
/// intensity is governed by the active visual preset and reduced-effects setting.
/// </summary>
public partial class ParticleLayer : CompositeDrawable
{
    private sealed class Particle
    {
        public required CircularProgress Disc { get; init; }
        public Vector2 Position { get; set; }
        public Vector2 Velocity { get; set; }
        public double BirthTime { get; init; }
        public double Lifetime { get; init; }
        public float StartSize { get; init; }
    }

    private sealed class Shockwave
    {
        public required CircularProgress Ring { get; init; }
        public double BirthTime { get; init; }
        public float StartRadius { get; init; }
        public float Growth { get; init; }
        public double Lifetime { get; init; }
    }

    private sealed class ArcFlash
    {
        public required CircularProgress Arc { get; init; }
        public double BirthTime { get; init; }
        public float Radius { get; init; }
        public double Lifetime { get; init; }
    }

    private readonly List<Particle> particles = new List<Particle>();
    private readonly List<Shockwave> shockwaves = new List<Shockwave>();
    private readonly List<ArcFlash> arcFlashes = new List<ArcFlash>();
    private readonly Random random = new Random(20261222);

    private float particleScale = 1f;
    private bool arcFlashesEnabled = true;

    /// <summary>Live effect counts for the diagnostic overlay.</summary>
    public int ParticleCount => particles.Count;
    public int EffectCount => particles.Count + shockwaves.Count + arcFlashes.Count;

    public ParticleLayer()
    {
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(0);
    }

    public void ApplySettings(VisualEffectSettings settings)
    {
        particleScale = settings.ParticleScale;
        arcFlashesEnabled = settings.ArcFlashesEnabled;
    }

    /// <summary>Spawn a burst of particles at an offset from the playfield centre.</summary>
    public void SpawnHit(Vector2 offset, Color4 colour, double gameTime, int count = 8, float speed = 130f)
    {
        count = Math.Max(1, (int)(count * particleScale));

        for (int i = 0; i < count; i++)
        {
            float angle = (float)(random.NextDouble() * 360);
            float magnitude = speed * (0.4f + (float)random.NextDouble() * 0.8f);
            var disc = ArcHelper.Disc(3, colour);
            disc.Position = offset;
            AddInternal(disc);

            particles.Add(new Particle
            {
                Disc = disc,
                Position = offset,
                Velocity = Core.Angular.ToVector(angle, magnitude),
                BirthTime = gameTime,
                Lifetime = 280 + random.NextDouble() * 260,
                StartSize = 2 + (float)random.NextDouble() * 2.5f
            });
        }
    }

    /// <summary>Spawn an expanding ring shockwave (used for Burst notes and combo milestones).</summary>
    public void SpawnShockwave(float startRadius, Color4 colour, double gameTime, float growth = 0.12f, double lifetime = 420)
    {
        if (particleScale <= 0.5f)
            return;

        var ring = ArcHelper.Ring(startRadius, 3, colour);
        ring.Alpha = 0.5f;
        AddInternal(ring);

        shockwaves.Add(new Shockwave
        {
            Ring = ring,
            BirthTime = gameTime,
            StartRadius = startRadius,
            Growth = growth,
            Lifetime = lifetime
        });
    }

    /// <summary>
    /// Spawn a short arc flash at a note's angle on the judgement ring — the primary
    /// impact feedback for a hit. Short and responsive, never obscure notes.
    /// </summary>
    public void SpawnArcFlash(float angle, float radius, Color4 colour, double gameTime)
    {
        if (!arcFlashesEnabled)
            return;

        var arc = ArcHelper.Arc(radius, 5, angle - 14, 28, colour, roundedCaps: true);
        arc.Alpha = 0.9f;
        AddInternal(arc);

        arcFlashes.Add(new ArcFlash
        {
            Arc = arc,
            BirthTime = gameTime,
            Radius = radius,
            Lifetime = 260
        });
    }

    public void UpdateGeometry(double gameTime, float elapsedMs)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            float age = (float)(gameTime - p.BirthTime);

            if (age > p.Lifetime)
            {
                particles.RemoveAt(i);
                p.Disc.RemoveAndDisposeImmediately();
                continue;
            }

            p.Position += p.Velocity * (elapsedMs / 1000f);
            p.Velocity *= 0.96f;

            float t = age / (float)p.Lifetime;
            p.Disc.Position = p.Position;
            float size = p.StartSize * (1f - t * 0.6f);
            p.Disc.Size = new Vector2(size * 2);
            p.Disc.Alpha = 1f - t;
        }

        for (int i = shockwaves.Count - 1; i >= 0; i--)
        {
            var s = shockwaves[i];
            float age = (float)(gameTime - s.BirthTime);

            if (age > s.Lifetime)
            {
                shockwaves.RemoveAt(i);
                s.Ring.RemoveAndDisposeImmediately();
                continue;
            }

            float radius = s.StartRadius + age * s.Growth;
            float outer = radius + 1.5f;
            s.Ring.Size = new Vector2(outer * 2);
            s.Ring.InnerRadius = Math.Clamp(3f / outer, 0.001f, 1f);
            s.Ring.Alpha = 0.5f * (1f - age / (float)s.Lifetime);
        }

        for (int i = arcFlashes.Count - 1; i >= 0; i--)
        {
            var f = arcFlashes[i];
            float age = (float)(gameTime - f.BirthTime);

            if (age > f.Lifetime)
            {
                arcFlashes.RemoveAt(i);
                f.Arc.RemoveAndDisposeImmediately();
                continue;
            }

            // Expand slightly outward while fading — a concise impact ripple.
            float radius = f.Radius + age * 0.02f;
            float outer = radius + 2.5f;
            f.Arc.Size = new Vector2(outer * 2);
            f.Arc.InnerRadius = Math.Clamp(5f / outer, 0.001f, 1f);
            f.Arc.Alpha = 0.9f * (1f - age / (float)f.Lifetime);
        }
    }
}

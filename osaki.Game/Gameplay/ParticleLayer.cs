using osaki.Game.UI;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osaki.Game.Gameplay;

/// <summary>
/// Hit particles, burst shockwaves and echo cascades. Purely visual;
/// disabled or reduced by the reduced-effects setting.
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
        public Color4 Colour { get; init; }
    }

    private sealed class Shockwave
    {
        public required CircularProgress Ring { get; init; }
        public double BirthTime { get; init; }
        public float StartRadius { get; init; }
        public float Growth { get; init; }
        public double Lifetime { get; init; }
    }

    private readonly List<Particle> particles = new List<Particle>();
    private readonly List<Shockwave> shockwaves = new List<Shockwave>();
    private readonly Random random = new Random(20261222);

    private bool reducedEffects;

    public ParticleLayer()
    {
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(0);
    }

    public void SetReducedEffects(bool reduced) => reducedEffects = reduced;

    /// <summary>Spawn a burst of particles at an offset from the playfield centre.</summary>
    public void SpawnHit(Vector2 offset, Color4 colour, double gameTime, int count = 8, float speed = 130f)
    {
        if (reducedEffects)
            count = Math.Min(count, 3);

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
                StartSize = 2 + (float)random.NextDouble() * 2.5f,
                Colour = colour
            });
        }
    }

    /// <summary>Spawn an expanding ring shockwave (used for Burst notes and combo milestones).</summary>
    public void SpawnShockwave(float startRadius, Color4 colour, double gameTime, float growth = 0.12f, double lifetime = 420)
    {
        if (reducedEffects)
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
    }
}

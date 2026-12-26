using System.Numerics;

namespace osaki.Game.Core;

/// <summary>
/// Angle helpers. All angles are in degrees, wrapped to [0, 360).
/// Positive angles run clockwise when viewed on screen (matching atan2 with y-down screen space).
/// </summary>
public static class Angular
{
    public const float FullCircle = 360f;

    public static float Wrap360(float angle)
    {
        float wrapped = angle % FullCircle;
        if (wrapped < 0)
            wrapped += FullCircle;
        return wrapped;
    }

    /// <summary>Signed shortest delta from <paramref name="from"/> to <paramref name="to"/>, in (-180, 180].</summary>
    public static float Delta(float from, float to)
    {
        float delta = Wrap360(to - from);
        if (delta > 180f)
            delta -= FullCircle;
        return delta;
    }

    /// <summary>Absolute shortest angular distance between two angles, in [0, 180].</summary>
    public static float Distance(float a, float b) => MathF.Abs(Delta(a, b));

    /// <summary>Move <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/> degrees.</summary>
    public static float MoveTowards(float current, float target, float maxDelta)
    {
        float delta = Delta(current, target);
        if (MathF.Abs(delta) <= maxDelta)
            return Wrap360(target);

        return Wrap360(current + MathF.Sign(delta) * maxDelta);
    }

    /// <summary>Shortest-path interpolation between two angles.</summary>
    public static float Lerp(float a, float b, float t) => Wrap360(a + Delta(a, b) * t);

    /// <summary>Circular mean of a set of angles (shortest-path aware).</summary>
    public static float Mean(IReadOnlyList<float> angles)
    {
        if (angles.Count == 0)
            return 0;

        // Anchor on the first angle and average the shortest deltas from it.
        float anchor = angles[0];
        float sum = 0;
        foreach (float a in angles)
            sum += Delta(anchor, a);

        return Wrap360(anchor + sum / angles.Count);
    }

    public static Vector2 ToVector(float angleDegrees, float radius)
    {
        float radians = angleDegrees * MathF.PI / 180f;
        return new Vector2(MathF.Cos(radians), MathF.Sin(radians)) * radius;
    }

    public static float FromVector(Vector2 v)
    {
        if (v == Vector2.Zero)
            return 0;

        return Wrap360(MathF.Atan2(v.Y, v.X) * 180f / MathF.PI);
    }
}

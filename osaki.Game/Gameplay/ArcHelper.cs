using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osaki.Game.Gameplay;

/// <summary>
/// Factories for ring geometry built on <see cref="CircularProgress"/>.
///
/// Framework shader facts (verified against sh_CircularProgressUtils.h):
///  - progress angle 0 is at the top of the sprite, sweeping clockwise;
///  - the ring hugs the outer edge of the sprite bounds;
///  - ring thickness = outerRadius * InnerRadius.
///
/// osaki angles are clockwise from the +X axis (screen space, y down), so an arc
/// starting at osaki angle A needs Rotation = A + 90.
/// </summary>
public static class ArcHelper
{
    public static CircularProgress Disc(float radius, Color4 colour) => new CircularProgress
    {
        Size = new Vector2(radius * 2),
        Anchor = Anchor.Centre,
        Origin = Anchor.Centre,
        Progress = 1,
        InnerRadius = 1,
        Colour = colour
    };

    public static CircularProgress Ring(float centrelineRadius, float thickness, Color4 colour) =>
        Arc(centrelineRadius, thickness, 0, 360, colour);

    public static CircularProgress Arc(float centrelineRadius, float thickness, float startAngle, float sweepDegrees, Color4 colour, bool roundedCaps = false)
    {
        float outer = centrelineRadius + thickness / 2f;
        float sweep = Math.Clamp(sweepDegrees, 0, 360);

        return new CircularProgress
        {
            Size = new Vector2(outer * 2),
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Rotation = startAngle + 90,
            Progress = sweep / 360f,
            InnerRadius = Math.Clamp(thickness / outer, 0.001f, 1f),
            RoundedCaps = roundedCaps,
            Colour = colour
        };
    }

    /// <summary>An arc that may sweep counter-clockwise (negative delta).</summary>
    public static CircularProgress SignedArc(float centrelineRadius, float thickness, float startAngle, float signedSweep, Color4 colour, bool roundedCaps = false)
    {
        return signedSweep >= 0
            ? Arc(centrelineRadius, thickness, startAngle, signedSweep, colour, roundedCaps)
            : Arc(centrelineRadius, thickness, startAngle + signedSweep, -signedSweep, colour, roundedCaps);
    }
}

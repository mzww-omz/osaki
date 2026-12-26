namespace osaki.Game.Core;

/// <summary>
/// Difficulty parameters. The difficulty system adjusts movement demands and judgement
/// tolerance; it never removes or retimes musical events.
/// </summary>
public sealed record DifficultyPreset(
    string Name,
    /// <summary>Maximum angular velocity (deg/s) the processed chart will demand.</summary>
    float MaxAngularVelocity,
    /// <summary>Maximum angular acceleration (deg/s^2) the processed chart will demand.</summary>
    float MaxAngularAcceleration,
    /// <summary>Half-window (degrees) for a Perfect judgement, before paddle width assist.</summary>
    float PerfectWindow,
    /// <summary>Half-window (degrees) for a Good judgement, before paddle width assist.</summary>
    float GoodWindow,
    /// <summary>Paddle half-width in degrees. Added to judgement windows as forgiveness.</summary>
    float PaddleHalfWidth,
    /// <summary>Note approach duration in milliseconds (spawn-to-ring travel time).</summary>
    float ApproachDuration,
    /// <summary>Ribbon tracking tolerance in degrees.</summary>
    float RibbonTolerance,
    /// <summary>Ribbon coverage in [0,1] required for Perfect.</summary>
    float RibbonPerfectCoverage,
    /// <summary>Ribbon coverage in [0,1] required for Good.</summary>
    float RibbonGoodCoverage,
    /// <summary>Full rotations required over a Spin's duration for full credit.</summary>
    float SpinTurnsRequired,
    /// <summary>Extra judgement window (degrees) granted to Burst notes, scaled by strength.</summary>
    float BurstWindowBonus);

public static class DifficultyPresets
{
    public static readonly DifficultyPreset Easy = new DifficultyPreset(
        Name: "Easy",
        MaxAngularVelocity: 220f,
        MaxAngularAcceleration: 900f,
        PerfectWindow: 22f,
        GoodWindow: 40f,
        PaddleHalfWidth: 14f,
        ApproachDuration: 1600f,
        RibbonTolerance: 30f,
        RibbonPerfectCoverage: 0.80f,
        RibbonGoodCoverage: 0.45f,
        SpinTurnsRequired: 0.75f,
        BurstWindowBonus: 14f);

    public static readonly DifficultyPreset Normal = new DifficultyPreset(
        Name: "Normal",
        MaxAngularVelocity: 360f,
        MaxAngularAcceleration: 1600f,
        PerfectWindow: 14f,
        GoodWindow: 28f,
        PaddleHalfWidth: 10f,
        ApproachDuration: 1200f,
        RibbonTolerance: 22f,
        RibbonPerfectCoverage: 0.88f,
        RibbonGoodCoverage: 0.55f,
        SpinTurnsRequired: 1f,
        BurstWindowBonus: 10f);

    public static readonly DifficultyPreset Expert = new DifficultyPreset(
        Name: "Expert",
        MaxAngularVelocity: 540f,
        MaxAngularAcceleration: 2600f,
        PerfectWindow: 9f,
        GoodWindow: 18f,
        PaddleHalfWidth: 7f,
        ApproachDuration: 900f,
        RibbonTolerance: 15f,
        RibbonPerfectCoverage: 0.93f,
        RibbonGoodCoverage: 0.65f,
        SpinTurnsRequired: 1.25f,
        BurstWindowBonus: 6f);

    public static readonly IReadOnlyList<DifficultyPreset> All = new[] { Easy, Normal, Expert };

    public static DifficultyPreset ByName(string name) =>
        All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) ?? Normal;
}

/// <summary>
/// Enforces the movement budget of a difficulty preset on a chart.
/// Timestamps are never modified; only angles (and ribbon end angles) are adjusted,
/// so the musical identity of the chart is preserved.
/// </summary>
public static class DifficultyProcessor
{
    private const int max_passes = 16;

    public static OsakiChart Apply(OsakiChart chart, DifficultyPreset preset)
    {
        var result = chart.Clone();
        result.DifficultyPreset = preset.Name;

        var events = result.Events.OrderBy(e => e.Time).ToList();
        result.Events = events;

        for (int pass = 0; pass < max_passes; pass++)
        {
            bool changed = enforce_velocity(events, preset) | enforce_acceleration(events, preset);
            if (!changed)
                break;
        }

        return result;
    }

    /// <summary>Limits the angular velocity demanded between consecutive events.</summary>
    private static bool enforce_velocity(List<OsakiEvent> events, DifficultyPreset preset)
    {
        bool changed = false;

        for (int i = 1; i < events.Count; i++)
        {
            var prev = events[i - 1];
            var cur = events[i];
            double dt = (cur.Time - prev.Time) / 1000.0;
            if (dt <= 0)
                continue;

            float maxDelta = preset.MaxAngularVelocity * (float)dt;
            float delta = Angular.Delta(prev.Angle, cur.Angle);

            if (MathF.Abs(delta) > maxDelta)
            {
                float excess = MathF.Abs(delta) - maxDelta;
                float shift = MathF.Sign(delta) * excess;
                cur.Angle = Angular.Wrap360(cur.Angle - shift);
                cur.EndAngle = Angular.Wrap360(cur.EndAngle - shift);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Limits the angular acceleration demanded at each event boundary.</summary>
    private static bool enforce_acceleration(List<OsakiEvent> events, DifficultyPreset preset)
    {
        bool changed = false;

        for (int i = 1; i < events.Count - 1; i++)
        {
            var prev = events[i - 1];
            var cur = events[i];
            var next = events[i + 1];

            double dtPrev = (cur.Time - prev.Time) / 1000.0;
            double dtNext = (next.Time - cur.Time) / 1000.0;
            if (dtPrev <= 0 || dtNext <= 0)
                continue;

            float vPrev = Angular.Delta(prev.Angle, cur.Angle) / (float)dtPrev;
            float vNext = Angular.Delta(cur.Angle, next.Angle) / (float)dtNext;

            float maxDv = preset.MaxAngularAcceleration * (float)Math.Min(dtPrev, dtNext);
            float dv = vNext - vPrev;

            if (MathF.Abs(dv) > maxDv)
            {
                // Dampen the outgoing velocity by pulling the next event back toward the current one.
                float excessVelocity = MathF.Abs(dv) - maxDv;
                float pullBack = MathF.Sign(vNext) * excessVelocity * (float)dtNext;
                next.Angle = Angular.Wrap360(next.Angle - pullBack);
                next.EndAngle = Angular.Wrap360(next.EndAngle - pullBack);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    /// The maximum angular velocity (deg/s) demanded between consecutive events of a chart.
    /// Used by tests and by the movement-budget verification.
    /// </summary>
    public static float MaxDemandedVelocity(OsakiChart chart)
    {
        float max = 0;
        var events = chart.Events.OrderBy(e => e.Time).ToList();

        for (int i = 1; i < events.Count; i++)
        {
            double dt = (events[i].Time - events[i - 1].Time) / 1000.0;
            if (dt <= 0)
                continue;

            max = MathF.Max(max, MathF.Abs(Angular.Delta(events[i - 1].Angle, events[i].Angle)) / (float)dt);
        }

        return max;
    }
}

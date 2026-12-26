namespace osaki.Game.Core.Conversion;

/// <summary>
/// Human-oriented pattern refinement, applied after radial angle assignment and before
/// difficulty processing. The goal is enjoyable osaki patterns from the original rhythmic
/// structure — not a literal projection of osu! coordinates:
///
///  - continuity:  pulls angles together when consecutive notes demand more than a
///                 comfortable angular velocity (softer than the hard difficulty budget);
///  - zigzag:      damps excessive back-and-forth (A→B→A) direction reversals while
///                 preserving small musical alternations (e.g. taiko don/kat);
///  - recovery:    after dense clusters, keeps the following note close to where the
///                 paddle already is, giving the player a chance to recover;
///  - transitions: pulls the note after a Spin/Ribbon toward the sustained note's end
///                 angle so note-type transitions feel continuous.
///
/// All passes are deterministic, preserve timestamps, event count, types and groups,
/// and shift Echo chain angles together with their primary note.
/// </summary>
public static class PatternRefiner
{
    /// <summary>Fraction of the preset's max velocity considered comfortable for refinement.</summary>
    public const float ComfortFraction = 0.6f;

    /// <summary>Direction reversals larger than this (degrees) are damped as zigzags.</summary>
    public const float ZigzagThreshold = 60f;

    /// <summary>Maximum angle (degrees) between a dense cluster's end and the recovery note.</summary>
    public const float RecoveryMaxAngle = 45f;

    /// <summary>Maximum angle (degrees) pulled after a sustained note ends.</summary>
    public const float TransitionMaxAngle = 60f;

    private const int continuity_passes = 4;
    private const double dense_gap_ms = 250;
    private const int dense_min_count = 4;

    public static List<OsakiEvent> Refine(IReadOnlyList<OsakiEvent> events, DifficultyPreset preset)
    {
        var list = events.OrderBy(e => e.Time).Select(e => e.Clone()).ToList();
        float comfortVelocity = preset.MaxAngularVelocity * ComfortFraction;

        for (int pass = 0; pass < continuity_passes; pass++)
            apply_continuity(list, comfortVelocity);

        apply_zigzag_damping(list);
        apply_recovery(list);
        apply_transitions(list);

        return list;
    }

    /// <summary>Shift an event's angles (including Echo chain angles) by a signed delta.</summary>
    private static void shift(OsakiEvent ev, float delta)
    {
        ev.Angle = Angular.Wrap360(ev.Angle + delta);
        ev.EndAngle = Angular.Wrap360(ev.EndAngle + delta);

        if (ev.Chain != null)
            foreach (var c in ev.Chain)
                shift(c, delta);
    }

    private static void apply_continuity(List<OsakiEvent> events, float comfortVelocity)
    {
        for (int i = 1; i < events.Count; i++)
        {
            var prev = events[i - 1];
            var cur = events[i];
            double dt = (cur.Time - prev.Time) / 1000.0;
            if (dt <= 0)
                continue;

            float maxDelta = comfortVelocity * (float)dt;
            float delta = Angular.Delta(prev.Angle, cur.Angle);

            if (MathF.Abs(delta) > maxDelta)
                shift(cur, -MathF.Sign(delta) * (MathF.Abs(delta) - maxDelta));
        }
    }

    private static void apply_zigzag_damping(List<OsakiEvent> events)
    {
        for (int i = 1; i < events.Count - 1; i++)
        {
            var a = events[i - 1];
            var b = events[i];
            var c = events[i + 1];

            if (b.Time <= a.Time || c.Time <= b.Time)
                continue;

            float d1 = Angular.Delta(a.Angle, b.Angle);
            float d2 = Angular.Delta(b.Angle, c.Angle);

            // A→B→A reversal with both legs large enough to feel like back-and-forth.
            if (MathF.Sign(d1) == -MathF.Sign(d2) && MathF.Abs(d1) > ZigzagThreshold && MathF.Abs(d2) > ZigzagThreshold)
            {
                float mean = Angular.Mean(new[] { a.Angle, c.Angle });
                float correction = Angular.Delta(b.Angle, mean) * 0.5f;
                shift(b, correction);
            }
        }
    }

    private static void apply_recovery(List<OsakiEvent> events)
    {
        int clusterStart = -1;

        for (int i = 1; i < events.Count; i++)
        {
            bool dense = events[i].Time - events[i - 1].Time < dense_gap_ms;

            if (dense && clusterStart < 0)
                clusterStart = i - 1;

            if (!dense && clusterStart >= 0)
            {
                int clusterLength = i - clusterStart;
                if (clusterLength >= dense_min_count && i < events.Count)
                {
                    // First note after a dense cluster: keep it close to the cluster's final angle.
                    var last = events[i - 1];
                    var next = events[i];
                    float delta = Angular.Delta(last.Angle, next.Angle);

                    if (MathF.Abs(delta) > RecoveryMaxAngle)
                        shift(next, -MathF.Sign(delta) * (MathF.Abs(delta) - RecoveryMaxAngle));
                }

                clusterStart = -1;
            }
        }
    }

    private static void apply_transitions(List<OsakiEvent> events)
    {
        for (int i = 0; i < events.Count - 1; i++)
        {
            var sustained = events[i];
            if (sustained.Type is not (NoteType.Spin or NoteType.Ribbon))
                continue;

            var next = events[i + 1];
            if (next.Time <= sustained.Time)
                continue;

            float endAngle = sustained.Type == NoteType.Ribbon ? sustained.EndAngle : sustained.Angle;
            float delta = Angular.Delta(endAngle, next.Angle);

            if (MathF.Abs(delta) > TransitionMaxAngle)
                shift(next, -MathF.Sign(delta) * (MathF.Abs(delta) - TransitionMaxAngle));
        }
    }
}

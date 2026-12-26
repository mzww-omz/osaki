namespace osaki.Game.Core;

public enum NoteType
{
    /// <summary>Basic note travelling toward the judgement ring.</summary>
    Pulse,

    /// <summary>A sequence of rhythmically related notes forming continuous movement.</summary>
    Stream,

    /// <summary>Sustained note with an angular trajectory over time.</summary>
    Ribbon,

    /// <summary>Emphasized note representing chords, accents or grouped events.</summary>
    Burst,

    /// <summary>Sustained rotational pattern; the player rotates to accumulate progress.</summary>
    Spin,

    /// <summary>Primary note followed by a chain of rhythmically related secondary events.</summary>
    Echo
}

public enum SourceRuleset
{
    Standard,
    Taiko,
    Catch,
    Mania
}

/// <summary>
/// A single playable event in an osaki chart. Times are in milliseconds from the audio start.
/// Angles are in degrees on the judgement ring.
/// </summary>
public sealed class OsakiEvent
{
    /// <summary>Hit timestamp in milliseconds.</summary>
    public double Time { get; set; }

    /// <summary>Judgement angle in degrees at <see cref="Time"/>.</summary>
    public float Angle { get; set; }

    public NoteType Type { get; set; }

    /// <summary>Duration in milliseconds. Used by Ribbon and Spin; zero for instantaneous notes.</summary>
    public double Duration { get; set; }

    /// <summary>Angle at the end of the trajectory. Used by Ribbon.</summary>
    public float EndAngle { get; set; }

    /// <summary>Emphasis in [0, 1]. Widens Burst presentation and judgement tolerance, scales score.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Groups related events (stream runs, echo chains) for visual linking. -1 = ungrouped.</summary>
    public int GroupId { get; set; } = -1;

    /// <summary>Echo secondary events (absolute times and angles). Null for non-Echo notes.</summary>
    public List<OsakiEvent>? Chain { get; set; }

    public double EndTime => Time + Duration + (Chain?.Count > 0 ? Chain.Max(c => c.Time + c.Duration) - Time : 0);

    public OsakiEvent Clone() => new OsakiEvent
    {
        Time = Time,
        Angle = Angle,
        Type = Type,
        Duration = Duration,
        EndAngle = EndAngle,
        Strength = Strength,
        GroupId = GroupId,
        Chain = Chain?.Select(c => c.Clone()).ToList()
    };
}

/// <summary>
/// Ruleset-agnostic musical event produced by the source parsers, before radial angle assignment.
/// </summary>
public sealed record UnifiedEvent(
    double Time,
    UnifiedKind Kind,
    double Duration,
    float AngleHint,
    float EndAngleHint,
    float Strength,
    int Column,
    int RepeatCount,
    IReadOnlyList<(double Time, float AngleHint)>? ChainHints = null);

public enum UnifiedKind
{
    /// <summary>A single tap (circle, don/kat, fruit, mania note).</summary>
    Tap,

    /// <summary>An accented or grouped tap (big note, chord, stack).</summary>
    Accent,

    /// <summary>A sustained object with a trajectory (slider body, hold, juice stream).</summary>
    Hold,

    /// <summary>A rapid sequence of taps over a duration (drumroll, droplet run).</summary>
    Roll,

    /// <summary>A rotational section (spinner, banana).</summary>
    Spinner,

    /// <summary>A tap followed by repeated echoes (slider with repeats).</summary>
    Chain
}

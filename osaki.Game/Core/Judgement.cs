namespace osaki.Game.Core;

/// <summary>
/// A time-ordered history of paddle angles. Provides shortest-path interpolated
/// angle lookups so judgement is a pure function of the paddle trajectory,
/// independent of the frame rate at which samples were captured.
/// </summary>
public sealed class PaddleTimeline
{
    private readonly List<(double Time, float Angle)> samples = new List<(double, float)>();

    public int Count => samples.Count;

    /// <summary>Add a sample. Times must be non-decreasing.</summary>
    public void AddSample(double time, float angle)
    {
        if (samples.Count > 0 && time < samples[^1].Time)
            throw new ArgumentException("Samples must be added in non-decreasing time order.", nameof(time));

        angle = Angular.Wrap360(angle);

        // Replace a duplicate timestamp rather than stacking samples.
        if (samples.Count > 0 && samples[^1].Time == time)
            samples[^1] = (time, angle);
        else
            samples.Add((time, angle));
    }

    public float AngleAt(double time)
    {
        if (samples.Count == 0)
            return 0;

        if (time <= samples[0].Time)
            return samples[0].Angle;

        if (time >= samples[^1].Time)
            return samples[^1].Angle;

        // Binary search for the surrounding pair.
        int lo = 0, hi = samples.Count - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (samples[mid].Time <= time)
                lo = mid;
            else
                hi = mid;
        }

        var (t0, a0) = samples[lo];
        var (t1, a1) = samples[hi];
        float t = (float)((time - t0) / (t1 - t0));
        return Angular.Lerp(a0, a1, t);
    }
}

public enum Judgement
{
    Perfect,
    Good,
    Miss
}

public sealed class JudgedEvent
{
    public required OsakiEvent Event { get; init; }
    public required Judgement Judgement { get; init; }

    /// <summary>Tracking coverage in [0,1] for sustained notes (Ribbon/Spin); 1 for instantaneous notes.</summary>
    public float Coverage { get; init; } = 1f;

    /// <summary>True for Echo chain secondaries.</summary>
    public bool IsChainElement { get; init; }

    /// <summary>
    /// Angular distance (degrees) between the paddle and the note angle at the hit timestamp.
    /// Recorded for instantaneous notes; 0 for sustained notes (which use Coverage instead).
    /// Used by the diagnostic overlay and game-feel analysis.
    /// </summary>
    public float AngularError { get; init; }
}

/// <summary>
/// Deterministic, timestamp-based judgement. The audio playback clock is the authoritative
/// timeline: samples are fed with audio-clock timestamps and every event is judged at its
/// intended hit timestamp from the interpolated paddle angle at that instant.
/// </summary>
public sealed class JudgementEngine
{
    /// <summary>Fixed sampling step for sustained-note coverage, so judgement does not depend on frame rate.</summary>
    public const double CoverageStep = 10.0;

    private readonly OsakiChart chart;
    private readonly DifficultyPreset preset;
    private readonly PaddleTimeline timeline = new PaddleTimeline();
    private readonly List<JudgedEvent> results = new List<JudgedEvent>();
    private readonly List<(double JudgeTime, OsakiEvent Event, bool IsChain)> units;
    private int nextUnit;

    public IReadOnlyList<JudgedEvent> Results => results;

    public JudgementEngine(OsakiChart chart, DifficultyPreset preset)
    {
        this.chart = chart;
        this.preset = preset;

        units = new List<(double, OsakiEvent, bool)>();
        foreach (var e in chart.Events)
        {
            double judgeTime = e.Type is NoteType.Ribbon or NoteType.Spin ? e.Time + e.Duration : e.Time;
            units.Add((judgeTime, e, false));

            if (e.Chain != null)
                foreach (var c in e.Chain)
                    units.Add((c.Time, c, true));
        }

        units.Sort((a, b) => a.JudgeTime.CompareTo(b.JudgeTime));
    }

    /// <summary>Feed a paddle sample captured at audio-clock time <paramref name="time"/> (ms).</summary>
    public void ProcessSample(double time, float angle)
    {
        timeline.AddSample(time, angle);

        while (nextUnit < units.Count && units[nextUnit].JudgeTime <= time)
        {
            var (judgeTime, ev, isChain) = units[nextUnit++];
            results.Add(judge(ev, isChain));
        }
    }

    /// <summary>Judge all remaining units (used at the end of a song; unplayed notes become misses).</summary>
    public void Flush()
    {
        while (nextUnit < units.Count)
        {
            var (judgeTime, ev, isChain) = units[nextUnit++];
            results.Add(judge(ev, isChain));
        }
    }

    /// <summary>Batch judgement of a whole chart against a recorded sample timeline. Used by tests and replays.</summary>
    public static List<JudgedEvent> JudgeAll(OsakiChart chart, DifficultyPreset preset, IReadOnlyList<(double Time, float Angle)> samples)
    {
        var engine = new JudgementEngine(chart, preset);
        foreach (var (t, a) in samples)
            engine.ProcessSample(t, a);
        engine.Flush();
        return engine.Results.ToList();
    }

    private JudgedEvent judge(OsakiEvent ev, bool isChain)
    {
        switch (ev.Type)
        {
            case NoteType.Ribbon:
                return judge_ribbon(ev, isChain);

            case NoteType.Spin:
                return judge_spin(ev, isChain);

            default:
                return judge_instantaneous(ev, isChain);
        }
    }

    private JudgedEvent judge_instantaneous(OsakiEvent ev, bool isChain)
    {
        float paddleAngle = timeline.AngleAt(ev.Time);
        float distance = Angular.Distance(paddleAngle, ev.Angle);

        float bonus = ev.Type == NoteType.Burst ? preset.BurstWindowBonus * ev.Strength : 0f;
        float perfectWindow = preset.PerfectWindow + bonus + preset.PaddleHalfWidth;
        float goodWindow = preset.GoodWindow + bonus + preset.PaddleHalfWidth;

        Judgement judgement = distance <= perfectWindow ? Judgement.Perfect
            : distance <= goodWindow ? Judgement.Good
            : Judgement.Miss;

        return new JudgedEvent { Event = ev, Judgement = judgement, IsChainElement = isChain, AngularError = distance };
    }

    private JudgedEvent judge_ribbon(OsakiEvent ev, bool isChain)
    {
        float tolerance = preset.RibbonTolerance + preset.PaddleHalfWidth;
        int total = 0, within = 0;

        for (double t = ev.Time; t <= ev.Time + ev.Duration + 1e-6; t += CoverageStep)
        {
            float progress = ev.Duration <= 0 ? 1f : (float)((t - ev.Time) / ev.Duration);
            float ribbonAngle = Angular.Lerp(ev.Angle, ev.EndAngle, Math.Clamp(progress, 0f, 1f));
            float paddleAngle = timeline.AngleAt(Math.Min(t, ev.Time + ev.Duration));

            total++;
            if (Angular.Distance(paddleAngle, ribbonAngle) <= tolerance)
                within++;
        }

        float coverage = total == 0 ? 0f : (float)within / total;
        return new JudgedEvent { Event = ev, Judgement = coverage_judgement(coverage), Coverage = coverage, IsChainElement = isChain };
    }

    private JudgedEvent judge_spin(OsakiEvent ev, bool isChain)
    {
        double required = 360.0 * preset.SpinTurnsRequired;
        double travel = 0;

        double t = ev.Time;
        float previous = timeline.AngleAt(t);
        while (t < ev.Time + ev.Duration - 1e-6)
        {
            double next = Math.Min(t + CoverageStep, ev.Time + ev.Duration);
            float angle = timeline.AngleAt(next);
            travel += MathF.Abs(Angular.Delta(previous, angle));
            previous = angle;
            t = next;
        }

        float coverage = required <= 0 ? 1f : (float)Math.Clamp(travel / required, 0, 1);
        return new JudgedEvent { Event = ev, Judgement = coverage_judgement(coverage), Coverage = coverage, IsChainElement = isChain };
    }

    private Judgement coverage_judgement(float coverage) =>
        coverage >= preset.RibbonPerfectCoverage ? Judgement.Perfect
        : coverage >= preset.RibbonGoodCoverage ? Judgement.Good
        : Judgement.Miss;
}

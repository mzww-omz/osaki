using osaki.Game.Core;

namespace osaki.Tests;

/// <summary>
/// Verifies the audio-synchronisation model: the audio playback clock is the authoritative
/// timeline, so judgement must remain correct under irregular frame delivery, clock jitter
/// and simulated drift — exactly the conditions a real game loop produces.
/// </summary>
[TestFixture]
public class AudioSyncTests
{
    private static DifficultyPreset preset => DifficultyPresets.Normal;

    private static OsakiChart chart() => new OsakiChart
    {
        Events = new List<OsakiEvent>
        {
            new OsakiEvent { Time = 1000, Angle = 90f, Type = NoteType.Pulse },
            new OsakiEvent { Time = 2000, Angle = 180f, Type = NoteType.Pulse },
            new OsakiEvent { Time = 3000, Angle = 270f, Type = NoteType.Pulse }
        }
    };

    /// <summary>The paddle angle as a function of *audio* time: 90 deg/s starting at 0.</summary>
    private static float paddle_angle_at(double audioTimeMs) => Angular.Wrap360(90f * (float)(audioTimeMs / 1000.0));

    [Test]
    public void Judgement_FollowsAudioClock_UnderIrregularFrameDelivery()
    {
        // Frames arrive at irregular intervals (simulating jitter, GC pauses, variable refresh).
        double[] frameTimes = { 0, 17, 103, 250, 251, 499, 500, 901, 1000, 1400, 1999, 2000, 2500, 2999, 3000, 3500 };

        var samples = frameTimes.Select(t => (t, paddle_angle_at(t))).ToList();
        var results = JudgementEngine.JudgeAll(chart(), preset, samples);

        Assert.That(results.Count, Is.EqualTo(3));
        Assert.That(results.All(r => r.Judgement == Judgement.Perfect), Is.True,
            $"got: {string.Join(",", results.Select(r => r.Judgement))}");
    }

    [Test]
    public void Judgement_FollowsAudioClock_UnderSimulatedDrift()
    {
        // The render loop falls behind the audio clock: frame N is delivered late,
        // but samples are still timestamped with the true audio time.
        // A frame-count-based clock would drift out of sync; the audio clock must not.
        var samples = new List<(double, float)>();
        double audioTime = 0;
        var random = new Random(1234); // deterministic jitter

        while (audioTime < 4000)
        {
            samples.Add((audioTime, paddle_angle_at(audioTime)));
            // Simulate a struggling renderer: frames take 5..40ms of wall time.
            audioTime += 5 + random.NextDouble() * 35;
        }

        var results = JudgementEngine.JudgeAll(chart(), preset, samples);

        Assert.That(results.All(r => r.Judgement == Judgement.Perfect), Is.True);
    }

    [Test]
    public void Timeline_InterpolatesAcrossIrregularIntervals()
    {
        var timeline = new PaddleTimeline();
        timeline.AddSample(0, 0f);
        timeline.AddSample(100, 90f);
        timeline.AddSample(1000, 180f);

        Assert.That(timeline.AngleAt(50), Is.EqualTo(45f).Within(1e-3));
        Assert.That(timeline.AngleAt(550), Is.EqualTo(135f).Within(1e-3));
        // Before the first sample and after the last, the timeline clamps.
        Assert.That(timeline.AngleAt(-100), Is.EqualTo(0f));
        Assert.That(timeline.AngleAt(5000), Is.EqualTo(180f));
    }

    [Test]
    public void Timeline_InterpolatesAcrossZeroWrapping()
    {
        var timeline = new PaddleTimeline();
        timeline.AddSample(0, 350f);
        timeline.AddSample(100, 10f);

        // Shortest path from 350 to 10 passes through 0.
        Assert.That(timeline.AngleAt(50), Is.EqualTo(0f).Within(1e-3));
    }

    [Test]
    public void Timeline_RejectsOutOfOrderSamples()
    {
        var timeline = new PaddleTimeline();
        timeline.AddSample(100, 0f);
        Assert.Throws<ArgumentException>(() => timeline.AddSample(50, 0f));
    }

    [Test]
    public void Timeline_DuplicateTimestamps_AreReplaced()
    {
        var timeline = new PaddleTimeline();
        timeline.AddSample(100, 0f);
        timeline.AddSample(100, 90f);

        Assert.That(timeline.Count, Is.EqualTo(1));
        Assert.That(timeline.AngleAt(100), Is.EqualTo(90f));
    }

    [Test]
    public void LateSamples_DoNotChangePastJudgements()
    {
        // A sample arriving after the hit timestamp must not retroactively change the judgement:
        // judgement happens when the audio clock passes the hit time.
        var engine = new JudgementEngine(chart(), preset);

        engine.ProcessSample(0, paddle_angle_at(0));
        engine.ProcessSample(1500, paddle_angle_at(1500)); // passes the 1000ms note

        Assert.That(engine.Results.Count, Is.EqualTo(1));
        Assert.That(engine.Results[0].Judgement, Is.EqualTo(Judgement.Perfect));

        engine.ProcessSample(2500, paddle_angle_at(2500));
        Assert.That(engine.Results.Count, Is.EqualTo(2));
        Assert.That(engine.Results[1].Judgement, Is.EqualTo(Judgement.Perfect));
    }
}

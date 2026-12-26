using osaki.Game.Core;

namespace osaki.Tests;

[TestFixture]
public class JudgementTests
{
    private static DifficultyPreset preset => DifficultyPresets.Normal;

    private static OsakiChart single_pulse_chart(double time = 1000, float angle = 90f) => new OsakiChart
    {
        Events = new List<OsakiEvent>
        {
            new OsakiEvent { Time = time, Angle = angle, Type = NoteType.Pulse }
        }
    };

    /// <summary>Simulates a paddle moving at constant angular velocity, sampled at the given frame rate.</summary>
    private static List<(double Time, float Angle)> moving_paddle_samples(double fromTime, double toTime, float fromAngle, float degPerSecond, double frameRateHz)
    {
        var samples = new List<(double, float)>();
        double dt = 1000.0 / frameRateHz;
        for (double t = fromTime; t <= toTime + 1e-6; t += dt)
            samples.Add((t, Angular.Wrap360(fromAngle + (float)(degPerSecond * (t - fromTime) / 1000.0))));
        return samples;
    }

    [Test]
    public void Perfect_WhenPaddleAlignedAtHitTimestamp()
    {
        var chart = single_pulse_chart(time: 1000, angle: 90f);
        // Paddle sits at 90 degrees around the hit time.
        var samples = new List<(double, float)> { (0, 90f), (2000, 90f) };

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results.Count, Is.EqualTo(1));
        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
    }

    [Test]
    public void Good_WhenPaddleSlightlyOffAtHitTimestamp()
    {
        var chart = single_pulse_chart(time: 1000, angle: 90f);
        // Normal preset: perfect window 14 + paddle 10 = 24; good window 28 + 10 = 38.
        var samples = new List<(double, float)> { (0, 90f + 30f), (2000, 90f + 30f) };

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Good));
    }

    [Test]
    public void Miss_WhenPaddleFarAwayAtHitTimestamp()
    {
        var chart = single_pulse_chart(time: 1000, angle: 90f);
        var samples = new List<(double, float)> { (0, 0f), (2000, 0f) };

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Miss));
    }

    [Test]
    public void Judgement_UsesAngleAtExactTimestamp_NotFrameTime()
    {
        // Paddle sweeps past the note angle exactly at t=1000ms.
        // At 60Hz frames land at 983.3 and 1000.0; judgement must use the interpolated angle at 1000.
        var chart = single_pulse_chart(time: 1000, angle: 90f);
        var samples = moving_paddle_samples(0, 2000, 0f, 90f, 60);

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
    }

    [TestCase(60.0)]
    [TestCase(120.0)]
    [TestCase(240.0)]
    [TestCase(1000.0)]
    public void Judgement_IsFrameRateIndependent(double frameRate)
    {
        // A chart with several pulses along a smooth paddle sweep.
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 500, Angle = 45f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 1000, Angle = 90f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 1500, Angle = 135f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 2000, Angle = 180f, Type = NoteType.Pulse }
            }
        };

        // Paddle rotates at 90 deg/s starting from 0 at t=0: angle(t) = 90 * t/1000.
        var samples = moving_paddle_samples(0, 2500, 0f, 90f, frameRate);
        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results.Count, Is.EqualTo(4));
        Assert.That(results.All(r => r.Judgement == Judgement.Perfect), Is.True,
            $"expected all perfect at {frameRate}Hz, got: {string.Join(",", results.Select(r => r.Judgement))}");
    }

    [Test]
    public void PaddleWidth_AssistsJudgement()
    {
        var chart = single_pulse_chart(time: 1000, angle: 90f);
        var strictPreset = DifficultyPresets.Normal with { PaddleHalfWidth = 0f };

        // 25 degrees off: outside the perfect window (14) but inside the good window (28) even without assist.
        var samples = new List<(double, float)> { (0, 115f), (2000, 115f) };
        var withoutAssist = JudgementEngine.JudgeAll(chart, strictPreset, samples);
        Assert.That(withoutAssist[0].Judgement, Is.EqualTo(Judgement.Good));

        // 35 degrees off: outside the good window without assist (28), inside with paddle width (28+10=38).
        var farSamples = new List<(double, float)> { (0, 125f), (2000, 125f) };
        var withAssist = JudgementEngine.JudgeAll(chart, preset, farSamples);
        var withoutAssistFar = JudgementEngine.JudgeAll(chart, strictPreset, farSamples);

        Assert.That(withAssist[0].Judgement, Is.EqualTo(Judgement.Good));
        Assert.That(withoutAssistFar[0].Judgement, Is.EqualTo(Judgement.Miss));
    }

    [Test]
    public void Burst_HasWiderJudgementWindow()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 90f, Type = NoteType.Burst, Strength = 1.5f }
            }
        };

        // 30 degrees off: a plain pulse would be Good at best; burst bonus (10 * 1.5 = 15) pushes it into Perfect (14+15+10=39).
        var samples = new List<(double, float)> { (0, 120f), (2000, 120f) };
        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
    }

    [Test]
    public void ComboAccumulates_AndBreaksOnMiss()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 2000, Angle = 0f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 3000, Angle = 180f, Type = NoteType.Pulse }, // missed
                new OsakiEvent { Time = 4000, Angle = 0f, Type = NoteType.Pulse }
            }
        };

        var samples = new List<(double, float)> { (0, 0f), (5000, 0f) };
        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        var score = new ScoreProcessor();
        score.ApplyAll(results);

        Assert.That(score.CountPerfect, Is.EqualTo(3));
        Assert.That(score.CountMiss, Is.EqualTo(1));
        Assert.That(score.MaxCombo, Is.EqualTo(2));
        Assert.That(score.Combo, Is.EqualTo(1));
        Assert.That(score.FullCombo, Is.False);
    }

    [Test]
    public void Accuracy_AndScore_AreDeterministic()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 2000, Angle = 30f, Type = NoteType.Pulse }, // good (30 <= 38)
                new OsakiEvent { Time = 3000, Angle = 180f, Type = NoteType.Pulse } // miss
            }
        };

        var samples = new List<(double, float)> { (0, 0f), (5000, 0f) };

        var run1 = JudgementEngine.JudgeAll(chart, preset, samples);
        var run2 = JudgementEngine.JudgeAll(chart, preset, samples);

        var score1 = new ScoreProcessor();
        score1.ApplyAll(run1);
        var score2 = new ScoreProcessor();
        score2.ApplyAll(run2);

        Assert.That(score1.Score, Is.EqualTo(score2.Score));
        Assert.That(score1.Accuracy, Is.EqualTo(score2.Accuracy));
        Assert.That(score1.Accuracy, Is.EqualTo((1 + 0.5) / 3).Within(1e-9));
        Assert.That(score1.Grade, Is.EqualTo(Grade.D));
    }

    [Test]
    public void Player_CanFinishSong_RegardlessOfMistakes()
    {
        // Every note missed: the song still completes with a full judgement distribution.
        var chart = new OsakiChart
        {
            Events = Enumerable.Range(0, 10)
                .Select(i => new OsakiEvent { Time = 1000 + i * 500, Angle = 180f, Type = NoteType.Pulse })
                .ToList()
        };

        var samples = new List<(double, float)> { (0, 0f), (10000, 0f) };
        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        var score = new ScoreProcessor();
        score.ApplyAll(results);

        Assert.That(results.Count, Is.EqualTo(10));
        Assert.That(score.TotalJudged, Is.EqualTo(10));
        Assert.That(score.CountMiss, Is.EqualTo(10));
        Assert.That(score.Grade, Is.EqualTo(Grade.D));
        Assert.That(score.Accuracy, Is.EqualTo(0.0));
    }
}

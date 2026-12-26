using osaki.Game.Core;

namespace osaki.Tests;

[TestFixture]
public class SustainedNoteTests
{
    private static DifficultyPreset preset => DifficultyPresets.Normal;

    /// <summary>
    /// Samples of a paddle ramping linearly (in unwrapped angle space, so full rotations are
    /// expressible) from <paramref name="fromAngle"/> to <paramref name="toAngle"/> over the
    /// given time range, then holding at the final angle.
    /// </summary>
    private static List<(double Time, float Angle)> ramp_samples(double fromTime, double toTime, float fromAngle, float toAngle, double frameRateHz = 120, double holdUntil = 0)
    {
        var samples = new List<(double, float)>();
        double dt = 1000.0 / frameRateHz;

        if (fromTime > 0)
            samples.Add((0, Angular.Wrap360(fromAngle)));

        for (double t = fromTime; t <= toTime + 1e-6; t += dt)
        {
            float progress = (float)((t - fromTime) / (toTime - fromTime));
            samples.Add((t, Angular.Wrap360(fromAngle + (toAngle - fromAngle) * progress)));
        }

        if (holdUntil > toTime)
            samples.Add((holdUntil, Angular.Wrap360(toAngle)));

        return samples;
    }

    [Test]
    public void Ribbon_Perfect_WhenTrackingTrajectory()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, EndAngle = 90f, Duration = 1000, Type = NoteType.Ribbon }
            }
        };

        // Paddle follows the ribbon exactly: 0 deg until t=1000, ramps to 90 deg at t=2000, holds.
        var samples = ramp_samples(1000, 2000, 0f, 90f, holdUntil: 3000);

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
        Assert.That(results[0].Coverage, Is.GreaterThan(0.95f));
    }

    [Test]
    public void Ribbon_Miss_WhenNotTracking()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, EndAngle = 90f, Duration = 1000, Type = NoteType.Ribbon }
            }
        };

        // Paddle stays opposite the ribbon the whole time.
        var samples = new List<(double, float)> { (0, 180f), (3000, 180f) };

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Miss));
        Assert.That(results[0].Coverage, Is.LessThan(0.1f));
    }

    [Test]
    public void Ribbon_PartialTracking_GivesGood()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, EndAngle = 0f, Duration = 1000, Type = NoteType.Ribbon }
            }
        };

        // Track the first 60% of the ribbon, then drift far away.
        var samples = new List<(double, float)> { (0, 0f) };
        samples.AddRange(ramp_samples(1000, 1600, 0f, 0f));
        samples.Add((1700, 180f));
        samples.Add((3000, 180f));

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Good));
        Assert.That(results[0].Coverage, Is.EqualTo(0.6f).Within(0.1f));
    }

    [Test]
    public void Ribbon_Judgement_IsFrameRateIndependent()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, EndAngle = 120f, Duration = 1000, Type = NoteType.Ribbon }
            }
        };

        foreach (double fps in new[] { 60.0, 120.0, 240.0, 1000.0 })
        {
            // Paddle tracks the ribbon trajectory exactly at every frame rate.
            var samples = ramp_samples(1000, 2000, 0f, 120f, fps, holdUntil: 2500);
            var results = JudgementEngine.JudgeAll(chart, preset, samples);
            Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect), $"at {fps}Hz");
        }
    }

    [Test]
    public void Spin_AccumulatesRotationProgress()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, Duration = 2000, Type = NoteType.Spin }
            }
        };

        // One full rotation during the 2s spin (Normal requires 1 turn).
        var samples = ramp_samples(1000, 3000, 0f, 360f, holdUntil: 3500);
        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
        Assert.That(results[0].Coverage, Is.EqualTo(1f).Within(0.05f));
    }

    [Test]
    public void Spin_Miss_WhenPaddleStationary()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, Duration = 2000, Type = NoteType.Spin }
            }
        };

        var samples = new List<(double, float)> { (0, 45f), (4000, 45f) };
        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Miss));
        Assert.That(results[0].Coverage, Is.EqualTo(0f).Within(1e-6));
    }

    [Test]
    public void Spin_IsAccessible_AtEasyDifficulty()
    {
        // Easy requires only 0.75 turns: three quarter turns during the spin earns full credit.
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, Duration = 2000, Type = NoteType.Spin }
            }
        };

        var samples = ramp_samples(1000, 3000, 0f, 270f, holdUntil: 3500);
        var results = JudgementEngine.JudgeAll(chart, DifficultyPresets.Easy, samples);

        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
    }

    [Test]
    public void Echo_ChainElements_AreJudgedIndividually()
    {
        var echo = new OsakiEvent
        {
            Time = 1000, Angle = 0f, Type = NoteType.Echo, GroupId = 7,
            Chain = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1500, Angle = 90f, Type = NoteType.Echo, GroupId = 7 },
                new OsakiEvent { Time = 2000, Angle = 180f, Type = NoteType.Echo, GroupId = 7 }
            }
        };

        var chart = new OsakiChart { Events = new List<OsakiEvent> { echo } };

        // Paddle hits the primary and the first echo, misses the second.
        var samples = new List<(double, float)>
        {
            (0, 0f), (1000, 0f), (1500, 90f), (1600, 0f), (3000, 0f)
        };

        var results = JudgementEngine.JudgeAll(chart, preset, samples);

        Assert.That(results.Count, Is.EqualTo(3));
        Assert.That(results.Count(r => r.IsChainElement), Is.EqualTo(2));
        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
        Assert.That(results[1].Judgement, Is.EqualTo(Judgement.Perfect));
        Assert.That(results[2].Judgement, Is.EqualTo(Judgement.Miss));
    }
}

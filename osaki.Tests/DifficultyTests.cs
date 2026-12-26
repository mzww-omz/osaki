using osaki.Game.Core;
using osaki.Game.Core.Conversion;

namespace osaki.Tests;

[TestFixture]
public class DifficultyTests
{
    [Test]
    public void ThreePresets_ExistWithOrderedForgiveness()
    {
        Assert.That(DifficultyPresets.All.Count, Is.EqualTo(3));

        Assert.That(DifficultyPresets.Easy.PerfectWindow, Is.GreaterThan(DifficultyPresets.Normal.PerfectWindow));
        Assert.That(DifficultyPresets.Normal.PerfectWindow, Is.GreaterThan(DifficultyPresets.Expert.PerfectWindow));
        Assert.That(DifficultyPresets.Easy.MaxAngularVelocity, Is.LessThan(DifficultyPresets.Expert.MaxAngularVelocity));
        Assert.That(DifficultyPresets.Easy.PaddleHalfWidth, Is.GreaterThan(DifficultyPresets.Expert.PaddleHalfWidth));
    }

    [Test]
    public void MovementBudget_IsEnforced()
    {
        // A chart demanding an impossible 180-degree jump in 100ms (1800 deg/s).
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 0f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 1100, Angle = 180f, Type = NoteType.Pulse },
                new OsakiEvent { Time = 1200, Angle = 0f, Type = NoteType.Pulse }
            }
        };

        foreach (var preset in DifficultyPresets.All)
        {
            var processed = DifficultyProcessor.Apply(chart, preset);
            float maxVelocity = DifficultyProcessor.MaxDemandedVelocity(processed);

            Assert.That(maxVelocity, Is.LessThanOrEqualTo(preset.MaxAngularVelocity + 1f),
                $"{preset.Name} budget exceeded: {maxVelocity} deg/s");
        }
    }

    [Test]
    public void DifficultyProcessing_PreservesTimestamps()
    {
        var beatmap = OsuBeatmapParser.Parse(Fixtures.StandardOsu);
        var raw = ChartConverter.RadialPatternGenerator.Generate(beatmap.Ruleset, ChartConverter.ToUnifiedEvents(beatmap), beatmap);

        var chart = new OsakiChart { Events = raw };
        var processed = DifficultyProcessor.Apply(chart, DifficultyPresets.Easy);

        var before = chart.Events.Select(e => e.Time).OrderBy(t => t).ToList();
        var after = processed.Events.Select(e => e.Time).OrderBy(t => t).ToList();

        Assert.That(after, Is.EqualTo(before));
        Assert.That(processed.Events.Count, Is.EqualTo(chart.Events.Count), "no events may be removed");
    }

    [Test]
    public void DifficultyProcessing_IsDeterministic()
    {
        var beatmap = OsuBeatmapParser.Parse(Fixtures.TaikoOsu);
        var chart = ChartConverter.Convert(beatmap, DifficultyPresets.Normal);

        var again = DifficultyProcessor.Apply(chart, DifficultyPresets.Normal);
        Assert.That(again.ComputeHash(), Is.EqualTo(chart.ComputeHash()));
    }

    [Test]
    public void DifficultyProcessing_PreservesMusicalIdentity()
    {
        // Event count, types and ordering survive difficulty processing.
        var beatmap = OsuBeatmapParser.Parse(Fixtures.ManiaOsu);
        var easy = ChartConverter.Convert(beatmap, DifficultyPresets.Easy);
        var expert = ChartConverter.Convert(beatmap, DifficultyPresets.Expert);

        Assert.That(easy.Events.Count, Is.EqualTo(expert.Events.Count));
        Assert.That(easy.Events.Select(e => e.Type), Is.EqualTo(expert.Events.Select(e => e.Type)));
        Assert.That(easy.Events.Select(e => e.Time), Is.EqualTo(expert.Events.Select(e => e.Time)));
    }

    [Test]
    public void ConvertedCharts_RespectMovementBudget()
    {
        foreach (string fixture in new[] { Fixtures.StandardOsu, Fixtures.TaikoOsu, Fixtures.CatchOsu, Fixtures.ManiaOsu })
        {
            var beatmap = OsuBeatmapParser.Parse(fixture);
            foreach (var preset in DifficultyPresets.All)
            {
                var chart = ChartConverter.Convert(beatmap, preset);
                float maxVelocity = DifficultyProcessor.MaxDemandedVelocity(chart);

                Assert.That(maxVelocity, Is.LessThanOrEqualTo(preset.MaxAngularVelocity + 1f),
                    $"{beatmap.Ruleset}/{preset.Name}: {maxVelocity} deg/s exceeds budget");
            }
        }
    }
}

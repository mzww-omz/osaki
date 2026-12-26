using osaki.Game.Core;
using osaki.Game.Core.Conversion;

namespace osaki.Tests;

[TestFixture]
public class PatternRefinerTests
{
    private static DifficultyPreset preset => DifficultyPresets.Normal;

    private static List<OsakiEvent> events(params (double Time, float Angle)[] data) =>
        data.Select(d => new OsakiEvent { Time = d.Time, Angle = d.Angle, Type = NoteType.Pulse }).ToList();

    [Test]
    public void Continuity_PullsExcessiveJumpsToComfortVelocity()
    {
        // 180 degrees in 100ms = 1800 deg/s; comfort = 0.6 * 360 = 216 deg/s.
        var refined = PatternRefiner.Refine(events((1000, 0), (1100, 180)), preset);

        float demanded = MathF.Abs(Angular.Delta(refined[0].Angle, refined[1].Angle)) / 0.1f;
        Assert.That(demanded, Is.LessThanOrEqualTo(preset.MaxAngularVelocity * PatternRefiner.ComfortFraction + 1f));
    }

    [Test]
    public void Continuity_PreservesComfortableMovement()
    {
        // 40 degrees in 500ms = 80 deg/s — well within comfort; must not be altered.
        var refined = PatternRefiner.Refine(events((1000, 0), (1500, 40), (2000, 80)), preset);

        Assert.That(Angular.Distance(refined[1].Angle, 40f), Is.LessThan(1e-3));
        Assert.That(Angular.Distance(refined[2].Angle, 80f), Is.LessThan(1e-3));
    }

    [Test]
    public void Zigzag_DampsExcessiveBackAndForth()
    {
        // A→B→A with 120-degree legs: the middle note should move toward the A/C mean.
        var refined = PatternRefiner.Refine(events((1000, 0), (1500, 120), (2000, 0)), preset);

        float middle = refined[1].Angle;
        Assert.That(Angular.Distance(middle, 0f), Is.LessThan(120f), "zigzag middle note should be pulled toward the endpoints");
        Assert.That(Angular.Distance(middle, 120f), Is.GreaterThan(1f), "but not left unchanged");
    }

    [Test]
    public void Zigzag_PreservesSmallMusicalAlternation()
    {
        // Taiko-style don/kat alternation of 50 degrees is musical, not a zigzag defect.
        var refined = PatternRefiner.Refine(events((1000, 0), (1500, 50), (2000, 0), (2500, 50)), preset);

        Assert.That(Angular.Distance(refined[1].Angle, 50f), Is.LessThan(1e-3));
        Assert.That(Angular.Distance(refined[3].Angle, 50f), Is.LessThan(1e-3));
    }

    [Test]
    public void Recovery_KeepsPostClusterNoteClose()
    {
        // Dense cluster of 5 notes within 250ms gaps, then a far-away note.
        var data = new List<(double, float)>
        {
            (1000, 0), (1100, 10), (1200, 20), (1300, 30), (1400, 40),
            (3000, 180) // recovery note, far from the cluster end (40)
        };

        var refined = PatternRefiner.Refine(data.Select(d => new OsakiEvent { Time = d.Item1, Angle = d.Item2, Type = NoteType.Pulse }).ToList(), preset);

        var recovery = refined[^1];
        Assert.That(Angular.Distance(recovery.Angle, refined[^2].Angle), Is.LessThanOrEqualTo(PatternRefiner.RecoveryMaxAngle + 1f));
    }

    [Test]
    public void Transitions_PullNoteAfterSustainedNoteTowardEndAngle()
    {
        var ribbon = new OsakiEvent { Time = 1000, Angle = 0, EndAngle = 90, Duration = 1000, Type = NoteType.Ribbon };
        var next = new OsakiEvent { Time = 2500, Angle = 300, Type = NoteType.Pulse };

        var refined = PatternRefiner.Refine(new List<OsakiEvent> { ribbon, next }, preset);

        Assert.That(Angular.Distance(refined[1].Angle, 90f), Is.LessThanOrEqualTo(PatternRefiner.TransitionMaxAngle + 1f));
    }

    [Test]
    public void Refinement_PreservesTimestampsTypesAndCounts()
    {
        var beatmap = OsuBeatmapParser.Parse(Fixtures.StandardOsu);
        var generated = ChartConverter.RadialPatternGenerator.Generate(beatmap.Ruleset, ChartConverter.ToUnifiedEvents(beatmap), beatmap);
        var refined = PatternRefiner.Refine(generated, preset);

        Assert.That(refined.Count, Is.EqualTo(generated.Count));
        Assert.That(refined.Select(e => e.Time), Is.EqualTo(generated.Select(e => e.Time)));
        Assert.That(refined.Select(e => e.Type), Is.EqualTo(generated.Select(e => e.Type)));
        Assert.That(refined.Select(e => e.GroupId), Is.EqualTo(generated.Select(e => e.GroupId)));
    }

    [Test]
    public void Refinement_ShiftsEchoChainsWithPrimary()
    {
        var echo = new OsakiEvent
        {
            Time = 1000, Angle = 0, Type = NoteType.Echo,
            Chain = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1500, Angle = 10, Type = NoteType.Echo },
                new OsakiEvent { Time = 2000, Angle = 20, Type = NoteType.Echo }
            }
        };
        // A far-away following note forces the continuity pass to move the echo's neighbours;
        // verify chain angles stay consistent with their primary when the primary is shifted.
        var far = new OsakiEvent { Time = 1100, Angle = 180, Type = NoteType.Pulse };

        var refined = PatternRefiner.Refine(new List<OsakiEvent> { echo, far }, preset);
        var refinedEcho = refined[0];

        float primaryShift = Angular.Delta(0, refinedEcho.Angle);
        Assert.That(Angular.Distance(refinedEcho.Chain![0].Angle, Angular.Wrap360(10 + primaryShift)), Is.LessThan(1e-2),
            "chain angles must shift together with the primary");
    }

    [Test]
    public void Refinement_IsDeterministic()
    {
        var beatmap = OsuBeatmapParser.Parse(Fixtures.TaikoOsu);
        var generated = ChartConverter.RadialPatternGenerator.Generate(beatmap.Ruleset, ChartConverter.ToUnifiedEvents(beatmap), beatmap);

        var first = PatternRefiner.Refine(generated, preset);
        var second = PatternRefiner.Refine(generated, preset);

        Assert.That(first.Select(e => (e.Time, e.Angle)), Is.EqualTo(second.Select(e => (e.Time, e.Angle))));
    }

    [Test]
    public void ConvertedCharts_RespectComfortVelocity()
    {
        foreach (string fixture in new[] { Fixtures.StandardOsu, Fixtures.TaikoOsu, Fixtures.CatchOsu, Fixtures.ManiaOsu })
        {
            var chart = ChartConverter.Convert(OsuBeatmapParser.Parse(fixture), preset);
            var events = chart.Events.OrderBy(e => e.Time).ToList();

            for (int i = 1; i < events.Count; i++)
            {
                double dt = (events[i].Time - events[i - 1].Time) / 1000.0;
                if (dt <= 0)
                    continue;

                float velocity = MathF.Abs(Angular.Delta(events[i - 1].Angle, events[i].Angle)) / (float)dt;
                Assert.That(velocity, Is.LessThanOrEqualTo(preset.MaxAngularVelocity + 1f),
                    $"{fixture[..20]}... event {i} demands {velocity} deg/s");
            }
        }
    }

    [Test]
    public void ConversionVersion_IsBumpedForPatternChanges()
    {
        Assert.That(OsakiChart.CurrentConversionVersion, Is.EqualTo(2),
            "Phase B pattern refinement changed generated charts; the version must be bumped");
    }
}

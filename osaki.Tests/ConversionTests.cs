using osaki.Game.Core;
using osaki.Game.Core.Conversion;

namespace osaki.Tests;

[TestFixture]
public class ConversionTests
{
    private static OsakiChart convert(string osuContent, DifficultyPreset? preset = null)
    {
        var beatmap = OsuBeatmapParser.Parse(osuContent);
        return ChartConverter.Convert(beatmap, preset ?? DifficultyPresets.Normal);
    }

    [Test]
    public void Standard_CirclesBecomePulses_SliderBecomesRibbon_SpinnerBecomesSpin()
    {
        var chart = convert(Fixtures.StandardOsu);

        Assert.That(chart.Ruleset, Is.EqualTo(SourceRuleset.Standard));
        Assert.That(chart.Events.Count(e => e.Type == NoteType.Pulse && e.Time == 1000), Is.EqualTo(1));
        Assert.That(chart.Events.Count(e => e.Type == NoteType.Pulse && e.Time == 1500), Is.EqualTo(1));

        var ribbon = chart.Events.FirstOrDefault(e => e.Type == NoteType.Ribbon);
        Assert.That(ribbon, Is.Not.Null);
        Assert.That(ribbon!.Time, Is.EqualTo(2000));
        Assert.That(ribbon.Duration, Is.GreaterThan(0));

        var spin = chart.Events.FirstOrDefault(e => e.Type == NoteType.Spin);
        Assert.That(spin, Is.Not.Null);
        Assert.That(spin!.Time, Is.EqualTo(3000));
        Assert.That(spin.Duration, Is.EqualTo(1000));
    }

    [Test]
    public void Standard_SimultaneousCirclesBecomeSingleBurst_NotArpeggiated()
    {
        var chart = convert(Fixtures.StandardOsu);

        var atFiveSeconds = chart.Events.Where(e => Math.Abs(e.Time - 5000) < 1).ToList();
        Assert.That(atFiveSeconds.Count, Is.EqualTo(1), "simultaneous circles must merge into one Burst");
        Assert.That(atFiveSeconds[0].Type, Is.EqualTo(NoteType.Burst));
        Assert.That(atFiveSeconds[0].Strength, Is.GreaterThan(1f));
    }

    [Test]
    public void Standard_SpatialRelationshipsInformAngles()
    {
        var chart = convert(Fixtures.StandardOsu);

        // Circle at (356,192) is to the right of the playfield centre (256,192) => angle ~0.
        var pulse = chart.Events.First(e => e.Time == 1500 && e.Type == NoteType.Pulse);
        Assert.That(Angular.Distance(pulse.Angle, 0f), Is.LessThan(1f));

        // Circle at (256,192) is the centre; angle is defined but arbitrary (0).
        var centre = chart.Events.First(e => e.Time == 1000 && e.Type == NoteType.Pulse);
        Assert.That(centre.Angle, Is.EqualTo(0f).Within(1e-4));
    }

    [Test]
    public void Taiko_NormalHitsBecomePulses_AccentsBecomeBursts_DrumrollBecomesStream()
    {
        var chart = convert(Fixtures.TaikoOsu);

        Assert.That(chart.Ruleset, Is.EqualTo(SourceRuleset.Taiko));
        Assert.That(chart.Events.Count(e => e.Type == NoteType.Pulse && e.Time == 1000), Is.EqualTo(1), "don");
        Assert.That(chart.Events.Count(e => e.Type == NoteType.Pulse && e.Time == 1500), Is.EqualTo(1), "kat");

        var burst = chart.Events.FirstOrDefault(e => e.Type == NoteType.Burst);
        Assert.That(burst, Is.Not.Null, "accented hit (finish) becomes Burst");
        Assert.That(burst!.Time, Is.EqualTo(2000));

        var stream = chart.Events.Where(e => e.Type == NoteType.Stream).ToList();
        Assert.That(stream.Count, Is.GreaterThanOrEqualTo(2), "drumroll becomes a stream sequence");
        Assert.That(stream.Select(e => e.GroupId).Distinct().Count(), Is.EqualTo(1), "stream notes share a group");
        Assert.That(stream.Min(e => e.Time), Is.EqualTo(3000));
    }

    [Test]
    public void Catch_FruitsBecomePulses_DropletsBecomeStream_BananaBecomesSpin()
    {
        var chart = convert(Fixtures.CatchOsu);

        Assert.That(chart.Ruleset, Is.EqualTo(SourceRuleset.Catch));
        Assert.That(chart.Events.Count(e => e.Type == NoteType.Pulse && e.Time == 1000), Is.EqualTo(1));

        var stream = chart.Events.Where(e => e.Type == NoteType.Stream).ToList();
        Assert.That(stream.Count, Is.GreaterThanOrEqualTo(2), "droplet sequence becomes Stream");
        Assert.That(stream.Min(e => e.Time), Is.EqualTo(1500));

        var spin = chart.Events.FirstOrDefault(e => e.Type == NoteType.Spin);
        Assert.That(spin, Is.Not.Null, "banana becomes Spin");
        Assert.That(spin!.Time, Is.EqualTo(3000));
    }

    [Test]
    public void Mania_SingleNotesBecomePulses_ChordsBecomeBurst_HoldsBecomeRibbons()
    {
        var chart = convert(Fixtures.ManiaOsu);

        Assert.That(chart.Ruleset, Is.EqualTo(SourceRuleset.Mania));

        // The 1000ms chord (two columns) merges into exactly one Burst.
        var atThousand = chart.Events.Where(e => Math.Abs(e.Time - 1000) < 1).ToList();
        Assert.That(atThousand.Count, Is.EqualTo(1), "mania chord must not be arpeggiated");
        Assert.That(atThousand[0].Type, Is.EqualTo(NoteType.Burst));

        Assert.That(chart.Events.Count(e => e.Type == NoteType.Pulse && e.Time == 1500), Is.EqualTo(1));

        var ribbon = chart.Events.FirstOrDefault(e => e.Type == NoteType.Ribbon);
        Assert.That(ribbon, Is.Not.Null, "long note becomes Ribbon");
        Assert.That(ribbon!.Time, Is.EqualTo(2000));
        Assert.That(ribbon.Duration, Is.EqualTo(1000));
    }

    [Test]
    public void Mania_ColumnPatternsInformAngles()
    {
        var chart = convert(Fixtures.ManiaOsu);

        // 4K columns are 128px wide: x=192 lands in column 1 => angle = -90 + 1.5*90 = 45.
        var pulse = chart.Events.First(e => e.Time == 1500 && e.Type == NoteType.Pulse);
        Assert.That(Angular.Distance(pulse.Angle, 45f), Is.LessThan(1f));

        // The hold at x=320 lands in column 2 => angle 135.
        var ribbon = chart.Events.First(e => e.Type == NoteType.Ribbon);
        Assert.That(Angular.Distance(ribbon.Angle, 135f), Is.LessThan(1f));
    }

    [Test]
    public void Conversion_IsDeterministic()
    {
        foreach (string fixture in new[] { Fixtures.StandardOsu, Fixtures.TaikoOsu, Fixtures.CatchOsu, Fixtures.ManiaOsu })
        {
            var first = convert(fixture);
            var second = convert(fixture);

            Assert.That(first.ComputeHash(), Is.EqualTo(second.ComputeHash()));
            Assert.That(first.ConversionVersion, Is.EqualTo(OsakiChart.CurrentConversionVersion));
        }
    }

    [Test]
    public void Conversion_PreservesMusicalTimestamps()
    {
        var beatmap = OsuBeatmapParser.Parse(Fixtures.ManiaOsu);
        var chart = ChartConverter.Convert(beatmap, DifficultyPresets.Easy);

        // Every source hit object time must appear in the chart (difficulty processing never retimes).
        foreach (var obj in beatmap.HitObjects)
            Assert.That(chart.Events.Any(e => Math.Abs(e.Time - obj.Time) < 1), Is.True, $"missing event at {obj.Time}");
    }

    [Test]
    public void Conversion_ProducesAllSixNoteTypes_AcrossRulesets()
    {
        // Standard fixture with a repeating slider produces an Echo chain.
        const string echoFixture = """
            osu file format v14

            [General]
            Mode: 0

            [Metadata]
            Title:Echo Fixture
            Artist:osaki tests
            Creator:osaki tests
            Version:Echo Test

            [Difficulty]
            CircleSize:4
            SliderMultiplier:1.4

            [TimingPoints]
            0,500,4,2,0,50,1,0

            [HitObjects]
            256,192,1000,2,0,B|356:192,3,100
            """;

        var chart = convert(echoFixture);
        var echo = chart.Events.FirstOrDefault(e => e.Type == NoteType.Echo);
        Assert.That(echo, Is.Not.Null, "repeating slider becomes Echo");
        Assert.That(echo!.Chain, Is.Not.Null);
        Assert.That(echo.Chain!.Count, Is.EqualTo(3), "one chain event per repeat");

        var allTypes = new[] { Fixtures.StandardOsu, Fixtures.TaikoOsu, Fixtures.CatchOsu, Fixtures.ManiaOsu, echoFixture }
            .SelectMany(f => convert(f).Events)
            .Select(e => e.Type)
            .ToHashSet();

        Assert.That(allTypes, Is.EquivalentTo(new[]
        {
            NoteType.Pulse, NoteType.Stream, NoteType.Ribbon, NoteType.Burst, NoteType.Spin, NoteType.Echo
        }));
    }
}

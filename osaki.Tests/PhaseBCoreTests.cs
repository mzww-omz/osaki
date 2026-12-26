using osaki.Game.Core;
using osaki.Game.Core.Conversion;

namespace osaki.Tests;

[TestFixture]
public class PhaseBCoreTests
{
    [Test]
    public void AngularError_IsRecordedForInstantaneousNotes()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 90f, Type = NoteType.Pulse }
            }
        };

        // Paddle 10 degrees off at the hit timestamp.
        var samples = new List<(double, float)> { (0, 100f), (2000, 100f) };
        var results = JudgementEngine.JudgeAll(chart, DifficultyPresets.Normal, samples);

        Assert.That(results[0].AngularError, Is.EqualTo(10f).Within(1e-3));
    }

    [Test]
    public void AngularError_IsZeroForPerfectAlignment()
    {
        var chart = new OsakiChart
        {
            Events = new List<OsakiEvent>
            {
                new OsakiEvent { Time = 1000, Angle = 90f, Type = NoteType.Pulse }
            }
        };

        var samples = new List<(double, float)> { (0, 90f), (2000, 90f) };
        var results = JudgementEngine.JudgeAll(chart, DifficultyPresets.Normal, samples);

        Assert.That(results[0].AngularError, Is.EqualTo(0f).Within(1e-6));
        Assert.That(results[0].Judgement, Is.EqualTo(Judgement.Perfect));
    }

    [Test]
    public void Parser_ReadsBackgroundArtworkFromEvents()
    {
        const string osu = """
            osu file format v14

            [General]
            AudioFilename:silent.wav
            Mode: 0

            [Events]
            //Background and Video events
            0,0,"background.jpg",0,0

            [HitObjects]
            256,192,1000,1,0
            """;

        var beatmap = OsuBeatmapParser.Parse(osu);
        Assert.That(beatmap.BackgroundFile, Is.EqualTo("background.jpg"));
    }

    [Test]
    public void Parser_HandlesBackgroundKeywordFormat()
    {
        const string osu = """
            osu file format v14

            [Events]
            Background,0,0,"art.png"

            [HitObjects]
            256,192,1000,1,0
            """;

        var beatmap = OsuBeatmapParser.Parse(osu);
        Assert.That(beatmap.BackgroundFile, Is.EqualTo("art.png"));
    }

    [Test]
    public void Import_CopiesBackgroundArtwork_ForLooseOsu()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "osaki-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string songDir = Path.Combine(tempDir, "song");
            Directory.CreateDirectory(songDir);

            const string osu = """
                osu file format v14

                [General]
                AudioFilename:silent.wav
                Mode: 0

                [Events]
                0,0,"bg.jpg",0,0

                [HitObjects]
                256,192,1000,1,0
                """;

            File.WriteAllText(Path.Combine(songDir, "fixture.osu"), osu);
            Fixtures.WriteSilentWav(Path.Combine(songDir, "silent.wav"));
            File.WriteAllBytes(Path.Combine(songDir, "bg.jpg"), new byte[] { 1, 2, 3 });

            var imported = osaki.Game.Core.Import.BeatmapImporter.Import(
                Path.Combine(songDir, "fixture.osu"), Path.Combine(tempDir, "library"));

            Assert.That(imported.BackgroundPath, Is.Not.Null);
            Assert.That(File.Exists(imported.BackgroundPath), Is.True);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Test]
    public void Taiko_PatternsUseSmallMusicalMovement()
    {
        // Phase B redesigned taiko anchors: consecutive taps should stay within a
        // comfortable angular distance instead of flipping 180 degrees.
        var chart = ChartConverter.Convert(OsuBeatmapParser.Parse(Fixtures.TaikoOsu), DifficultyPresets.Normal);
        var taps = chart.Events.Where(e => e.Type == NoteType.Pulse).OrderBy(e => e.Time).ToList();

        Assert.That(taps.Count, Is.GreaterThanOrEqualTo(2));
        for (int i = 1; i < taps.Count; i++)
        {
            double dt = (taps[i].Time - taps[i - 1].Time) / 1000.0;
            float velocity = MathF.Abs(Angular.Delta(taps[i - 1].Angle, taps[i].Angle)) / (float)dt;
            Assert.That(velocity, Is.LessThanOrEqualTo(DifficultyPresets.Normal.MaxAngularVelocity + 1f));
        }
    }
}

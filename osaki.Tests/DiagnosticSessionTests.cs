using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.Diagnostics;
using osu.Framework.Platform;

namespace osaki.Tests;

[TestFixture]
public class DiagnosticSessionTests
{
    [Test]
    public void Session_AggregatesFrameAndJudgementSamples()
    {
        var session = new DiagnosticSession();

        session.SampleFrame(16.6, 0.5);
        session.SampleFrame(20.0, 3.2);
        session.SampleFrame(8.3, -1.0);

        session.SampleJudgement(new JudgedEvent
        {
            Event = new OsakiEvent { Time = 0, Angle = 0, Type = NoteType.Pulse },
            Judgement = Judgement.Perfect,
            AngularError = 4f
        }, combo: 5);

        session.SampleJudgement(new JudgedEvent
        {
            Event = new OsakiEvent { Time = 0, Angle = 0, Type = NoteType.Pulse },
            Judgement = Judgement.Miss,
            AngularError = 90f
        }, combo: 0);

        Assert.That(session.MaxClockDeviationMs, Is.EqualTo(3.2));
        Assert.That(session.JudgementCount, Is.EqualTo(2));
        Assert.That(session.PerfectCount, Is.EqualTo(1));
        Assert.That(session.MissCount, Is.EqualTo(1));
        Assert.That(session.MaxCombo, Is.EqualTo(5));
        Assert.That(session.AngularErrorCount, Is.EqualTo(2));
    }

    [Test]
    public void Report_ContainsRuntimeAndConfig_WithoutPersonalContent()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "osaki-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var storage = new NativeStorage(tempDir);
            var config = new OsakiConfigManager(storage);
            var chart = new OsakiChart
            {
                Title = "Secret Song Title",
                Artist = "Private Artist",
                Ruleset = SourceRuleset.Standard,
                Events = new List<OsakiEvent>
                {
                    new OsakiEvent { Time = 1000, Angle = 0, Type = NoteType.Pulse },
                    new OsakiEvent { Time = 2000, Angle = 90, Type = NoteType.Burst }
                }
            };

            var session = new DiagnosticSession();
            session.SampleFrame(16.6, 1.0);

            string report = session.BuildReport(config, chart, DifficultyPresets.Normal);

            Assert.That(report, Does.Contain("osaki diagnostic report"));
            Assert.That(report, Does.Contain("difficulty preset: Normal"));
            Assert.That(report, Does.Contain("ruleset:           Standard"));
            Assert.That(report, Does.Contain("frame time avg:"));
            Assert.That(report, Does.Contain("max clock deviation:"));

            // No personal information or imported content metadata may leak into the report.
            Assert.That(report, Does.Not.Contain("Secret Song Title"));
            Assert.That(report, Does.Not.Contain("Private Artist"));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Test]
    public void Report_Export_WritesSingleFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "osaki-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var storage = new NativeStorage(tempDir);
            var config = new OsakiConfigManager(storage);
            var chart = new OsakiChart { Events = new List<OsakiEvent>() };

            var session = new DiagnosticSession();
            string path = session.Export(storage, config, chart, DifficultyPresets.Easy);

            Assert.That(File.Exists(path), Is.True);
            Assert.That(Path.GetFileName(path), Does.StartWith("osaki-diagnostic-"));
            Assert.That(File.ReadAllText(path), Does.Contain("difficulty preset: Easy"));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}

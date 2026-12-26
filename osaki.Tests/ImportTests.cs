using System.IO.Compression;
using osaki.Game.Core;
using osaki.Game.Core.Import;

namespace osaki.Tests;

[TestFixture]
public class ImportTests
{
    private string tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "osaki-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        try { Directory.Delete(tempDir, true); } catch { }
    }

    [Test]
    public void Import_LooseOsu_WithSilentAudio()
    {
        string songDir = Path.Combine(tempDir, "song");
        Directory.CreateDirectory(songDir);
        string osuPath = Path.Combine(songDir, "fixture.osu");
        File.WriteAllText(osuPath, Fixtures.StandardOsu);
        Fixtures.WriteSilentWav(Path.Combine(songDir, "silent.wav"));

        string libraryDir = Path.Combine(tempDir, "library");
        var imported = BeatmapImporter.Import(osuPath, libraryDir);

        Assert.That(imported.Data.Title, Is.EqualTo("Fixture Song"));
        Assert.That(imported.Data.Ruleset, Is.EqualTo(osaki.Game.Core.SourceRuleset.Standard));
        Assert.That(imported.AudioPath, Is.Not.Null, "audio copied alongside the .osu");
        Assert.That(File.Exists(imported.AudioPath), Is.True);
        Assert.That(File.Exists(imported.OsuPath), Is.True);
    }

    [Test]
    public void Import_Osz_ExtractsBeatmapAndAudio()
    {
        string oszPath = Path.Combine(tempDir, "fixture.osz");
        using (var archive = ZipFile.Open(oszPath, ZipArchiveMode.Create))
        {
            var osuEntry = archive.CreateEntry("fixture.osu");
            using (var writer = new StreamWriter(osuEntry.Open()))
                writer.Write(Fixtures.TaikoOsu);

            var wavEntry = archive.CreateEntry("silent.wav");
            using (var wavStream = wavEntry.Open())
            {
                string wavPath = Path.Combine(tempDir, "silent.wav");
                Fixtures.WriteSilentWav(wavPath);
                using var read = File.OpenRead(wavPath);
                read.CopyTo(wavStream);
            }
        }

        string libraryDir = Path.Combine(tempDir, "library");
        var imported = BeatmapImporter.Import(oszPath, libraryDir);

        Assert.That(imported.Data.Ruleset, Is.EqualTo(osaki.Game.Core.SourceRuleset.Taiko));
        Assert.That(imported.AudioPath, Is.Not.Null);
        Assert.That(File.Exists(imported.AudioPath), Is.True);
    }

    [Test]
    public void Import_IsDeterministic_SameContentSameId()
    {
        string songDir = Path.Combine(tempDir, "song");
        Directory.CreateDirectory(songDir);
        string osuPath = Path.Combine(songDir, "fixture.osu");
        File.WriteAllText(osuPath, Fixtures.ManiaOsu);

        string libraryDir = Path.Combine(tempDir, "library");
        var first = BeatmapImporter.Import(osuPath, libraryDir);
        var second = BeatmapImporter.Import(osuPath, libraryDir);

        Assert.That(second.Id, Is.EqualTo(first.Id));
    }

    [Test]
    public void Library_LoadsImportedBeatmaps()
    {
        string songDir = Path.Combine(tempDir, "song");
        Directory.CreateDirectory(songDir);
        File.WriteAllText(Path.Combine(songDir, "a.osu"), Fixtures.StandardOsu);
        File.WriteAllText(Path.Combine(songDir, "b.osu"), Fixtures.ManiaOsu);

        string libraryDir = Path.Combine(tempDir, "library");
        BeatmapImporter.Import(Path.Combine(songDir, "a.osu"), libraryDir);
        BeatmapImporter.Import(Path.Combine(songDir, "b.osu"), libraryDir);

        var all = BeatmapLibrary.LoadAll(libraryDir);

        Assert.That(all.Count, Is.EqualTo(2));
        Assert.That(all.Select(b => b.Data.Ruleset), Is.EquivalentTo(new[]
        {
            osaki.Game.Core.SourceRuleset.Standard, osaki.Game.Core.SourceRuleset.Mania
        }));
    }

    [Test]
    public void Import_RejectsUnsupportedFiles()
    {
        string path = Path.Combine(tempDir, "notes.txt");
        File.WriteAllText(path, "hello");

        Assert.Throws<ArgumentException>(() => BeatmapImporter.Import(path, Path.Combine(tempDir, "library")));
    }
}

using osaki.Game.Core;
using osaki.Game.Core.Conversion;
using osaki.Game.Core.Import;
using osu.Framework.Platform;

namespace osaki.Game;

/// <summary>
/// Framework-facing beatmap library: owns the on-disk library inside game storage,
/// and caches converted charts per (beatmap, difficulty preset).
/// </summary>
public class OsakiBeatmapLibrary
{
    private readonly Storage storage;
    private readonly Dictionary<(string Id, string Preset), OsakiChart> chartCache = new Dictionary<(string, string), OsakiChart>();

    public OsakiBeatmapLibrary(Storage storage)
    {
        this.storage = storage;
        Reload();
    }

    public string LibraryPath => storage.GetFullPath("beatmaps", true);

    public List<ImportedBeatmap> Beatmaps { get; private set; } = new List<ImportedBeatmap>();

    public void Reload() => Beatmaps = BeatmapLibrary.LoadAll(LibraryPath);

    public ImportedBeatmap Import(string sourcePath)
    {
        var imported = BeatmapImporter.Import(sourcePath, LibraryPath);
        Reload();
        return imported;
    }

    /// <summary>Returns the playable chart for a beatmap at a difficulty preset, converted deterministically and cached.</summary>
    public OsakiChart GetChart(ImportedBeatmap beatmap, DifficultyPreset preset)
    {
        var key = (beatmap.Id, preset.Name);
        if (chartCache.TryGetValue(key, out var cached))
            return cached;

        var data = OsuBeatmapParser.Parse(File.ReadAllText(beatmap.OsuPath));
        var chart = ChartConverter.Convert(data, preset);
        chartCache[key] = chart;
        return chart;
    }

    /// <summary>Full path of the directory containing a beatmap's audio file.</summary>
    public string GetBeatmapDirectory(ImportedBeatmap beatmap) => beatmap.Directory;

    /// <summary>Storage rooted at a beatmap's directory, for audio loading.</summary>
    public Storage GetBeatmapStorage(ImportedBeatmap beatmap) => storage.GetStorageForDirectory($"beatmaps/{beatmap.Id}");
}

using System.Text.Json;
using osaki.Game.Core;
using osaki.Game.Core.Import;
using osu.Framework.Platform;

namespace osaki.Game;

public sealed record PlayResult(
    long Score,
    double Accuracy,
    int MaxCombo,
    int CountPerfect,
    int CountGood,
    int CountMiss,
    bool FullCombo,
    string Grade);

public sealed record ScoreEntry(long Score, double Accuracy, string Grade, DateTime AchievedAt);

/// <summary>Persistent personal bests, stored as JSON in game storage.</summary>
public class ScoreStore
{
    private readonly string filePath;
    private readonly Dictionary<string, ScoreEntry> entries = new Dictionary<string, ScoreEntry>();

    public ScoreStore(Storage storage)
    {
        filePath = storage.GetFullPath("scores.json");

        try
        {
            if (File.Exists(filePath))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, ScoreEntry>>(File.ReadAllText(filePath));
                if (loaded != null)
                    foreach (var pair in loaded)
                        entries[pair.Key] = pair.Value;
            }
        }
        catch
        {
            // A corrupt score file must not prevent play; start fresh.
        }
    }

    private static string key(string beatmapId, string preset) => $"{beatmapId}:{preset}";

    public ScoreEntry? GetBest(string beatmapId, string preset) =>
        entries.TryGetValue(key(beatmapId, preset), out var entry) ? entry : null;

    /// <summary>Submit a result. Returns true when it is a new personal best.</summary>
    public bool Submit(string beatmapId, string preset, PlayResult result)
    {
        string k = key(beatmapId, preset);
        bool isBest = !entries.TryGetValue(k, out var existing) || result.Score > existing.Score;

        if (isBest)
        {
            entries[k] = new ScoreEntry(result.Score, result.Accuracy, result.Grade, DateTime.UtcNow);

            try
            {
                File.WriteAllText(filePath, JsonSerializer.Serialize(entries));
            }
            catch
            {
                // Best-effort persistence.
            }
        }

        return isBest;
    }
}

/// <summary>Shared session state for retry flows between screens.</summary>
public class OsakiSession
{
    public bool RetryRequested { get; set; }
    public ImportedBeatmap? LastBeatmap { get; set; }
    public DifficultyPreset LastPreset { get; set; } = DifficultyPresets.Normal;
    public bool LastVisualizerMode { get; set; }

    public readonly ScoreStore Scores;

    public OsakiSession(Storage storage)
    {
        Scores = new ScoreStore(storage);
    }

    public void RequestRetry(ImportedBeatmap beatmap, DifficultyPreset preset, bool visualizerMode)
    {
        LastBeatmap = beatmap;
        LastPreset = preset;
        LastVisualizerMode = visualizerMode;
        RetryRequested = true;
    }
}

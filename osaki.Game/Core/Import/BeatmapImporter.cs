using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using osaki.Game.Core.Conversion;

namespace osaki.Game.Core.Import;

public sealed class ImportedBeatmap
{
    public required string Id { get; init; }
    public required string Directory { get; init; }
    public required string OsuPath { get; init; }
    public required BeatmapData Data { get; init; }

    /// <summary>Full path of the audio file, or null when the beatmap has no audio.</summary>
    public string? AudioPath => locate(Data.AudioFilename);

    /// <summary>Full path of the background artwork, or null when unavailable.</summary>
    public string? BackgroundPath => locate(Data.BackgroundFile);

    private string? locate(string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return null;

        string candidate = Path.Combine(Directory, fileName);
        return File.Exists(candidate) ? candidate : null;
    }
}

/// <summary>
/// Imports locally provided .osu and .osz files into a beatmap library directory.
/// No content is downloaded; only user-provided local files are read.
/// </summary>
public static class BeatmapImporter
{
    public static bool IsSupportedFile(string path)
    {
        string ext = Path.GetExtension(path);
        return ext.Equals(".osu", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".osz", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Imports a .osu or .osz file into <paramref name="libraryDir"/>.
    /// Returns the imported beatmap. Throws on invalid or unsupported content.
    /// </summary>
    public static ImportedBeatmap Import(string sourcePath, string libraryDir)
    {
        if (!IsSupportedFile(sourcePath))
            throw new ArgumentException($"Unsupported beatmap file: {sourcePath}");

        string ext = Path.GetExtension(sourcePath);
        string workingDir;

        if (ext.Equals(".osz", StringComparison.OrdinalIgnoreCase))
        {
            // Extract into a temp staging directory first so the content hash can name the final directory.
            workingDir = Path.Combine(Path.GetTempPath(), "osaki-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workingDir);
            extract_osz(sourcePath, workingDir);
        }
        else
        {
            workingDir = Path.Combine(Path.GetTempPath(), "osaki-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workingDir);
            File.Copy(sourcePath, Path.Combine(workingDir, Path.GetFileName(sourcePath)));

            // Loose .osu files reference audio and artwork by name; copy them alongside when present.
            string sourceDir = Path.GetDirectoryName(Path.GetFullPath(sourcePath))!;
            string stagedOsu = Path.Combine(workingDir, Path.GetFileName(sourcePath));

            foreach (string reference in new[] { try_read_audio_filename(stagedOsu), try_read_background_filename(stagedOsu) })
            {
                if (string.IsNullOrEmpty(reference))
                    continue;

                string assetSource = Path.Combine(sourceDir, reference);
                if (File.Exists(assetSource))
                    File.Copy(assetSource, Path.Combine(workingDir, reference));
            }
        }

        try
        {
            string osuPath = Directory.GetFiles(workingDir, "*.osu").OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault()
                             ?? throw new InvalidDataException("No .osu file found in the imported archive.");

            string content = File.ReadAllText(osuPath);
            var data = OsuBeatmapParser.Parse(content);

            string id = content_hash(content);
            string targetDir = Path.Combine(libraryDir, id);

            if (Directory.Exists(targetDir))
                Directory.Delete(targetDir, true);

            Directory.CreateDirectory(targetDir);
            foreach (string file in Directory.GetFiles(workingDir))
                File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)));

            return new ImportedBeatmap
            {
                Id = id,
                Directory = targetDir,
                OsuPath = Path.Combine(targetDir, Path.GetFileName(osuPath)),
                Data = data
            };
        }
        finally
        {
            try { Directory.Delete(workingDir, true); } catch { /* best effort */ }
        }
    }

    private static string try_read_audio_filename(string osuPath)
    {
        foreach (string line in File.ReadLines(osuPath))
        {
            if (line.StartsWith("AudioFilename:"))
                return line["AudioFilename:".Length..].Trim();
        }

        return string.Empty;
    }

    private static string try_read_background_filename(string osuPath)
    {
        bool inEvents = false;

        foreach (string line in File.ReadLines(osuPath))
        {
            if (line.StartsWith("["))
            {
                inEvents = line.StartsWith("[Events]");
                continue;
            }

            if (!inEvents)
                continue;

            if (line.StartsWith("0,0") || line.StartsWith("Background"))
            {
                int firstQuote = line.IndexOf('"');
                int lastQuote = line.LastIndexOf('"');
                if (firstQuote >= 0 && lastQuote > firstQuote)
                    return line[(firstQuote + 1)..lastQuote];
            }
        }

        return string.Empty;
    }

    private static void extract_osz(string oszPath, string targetDir)
    {
        using var archive = ZipFile.OpenRead(oszPath);
        foreach (var entry in archive.Entries)
        {
            // Flatten directories and sanitize names to keep extraction inside the target directory.
            string name = Path.GetFileName(entry.FullName);
            if (string.IsNullOrEmpty(name))
                continue;

            entry.ExtractToFile(Path.Combine(targetDir, name), true);
        }
    }

    private static string content_hash(string content)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }
}

/// <summary>Scans a library directory of imported beatmaps.</summary>
public static class BeatmapLibrary
{
    public static List<ImportedBeatmap> LoadAll(string libraryDir)
    {
        var result = new List<ImportedBeatmap>();
        if (!Directory.Exists(libraryDir))
            return result;

        foreach (string dir in Directory.GetDirectories(libraryDir).OrderBy(d => d, StringComparer.Ordinal))
        {
            string? osuPath = Directory.GetFiles(dir, "*.osu").OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault();
            if (osuPath == null)
                continue;

            try
            {
                var data = OsuBeatmapParser.Parse(File.ReadAllText(osuPath));
                result.Add(new ImportedBeatmap
                {
                    Id = Path.GetFileName(dir),
                    Directory = dir,
                    OsuPath = osuPath,
                    Data = data
                });
            }
            catch
            {
                // Skip unparsable entries; one bad beatmap must not break the library.
            }
        }

        return result;
    }
}

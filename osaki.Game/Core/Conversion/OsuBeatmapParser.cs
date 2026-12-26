using System.Globalization;
using osuTK;

namespace osaki.Game.Core.Conversion;

public sealed class TimingPoint
{
    public double Time { get; init; }

    /// <summary>Milliseconds per beat. Negative for inherited (SV) points.</summary>
    public double BeatLength { get; init; }

    public bool Inherited => BeatLength < 0;

    /// <summary>Slider velocity multiplier from an inherited point (1.0 for uninherited).</summary>
    public double SliderVelocity => Inherited ? Math.Clamp(-BeatLength / 100.0, 0.1, 10.0) : 1.0;
}

public sealed class HitObjectData
{
    public int X { get; init; }
    public int Y { get; init; }
    public double Time { get; init; }
    public int Type { get; init; }
    public int HitSound { get; init; }
    public string[] Extras { get; init; } = Array.Empty<string>();

    public bool IsCircle => (Type & 1) != 0;
    public bool IsSlider => (Type & 2) != 0;
    public bool IsSpinner => (Type & 8) != 0;
    public bool IsBigNote => (Type & 16) != 0;
    public bool IsHold => (Type & 128) != 0;

    /// <summary>End time for spinners, holds and drumrolls; null when not applicable or unparsable.</summary>
    public double? EndTime
    {
        get
        {
            if (Extras.Length == 0)
                return null;

            string raw = Extras[0];
            int colon = raw.IndexOf(':');
            if (colon >= 0)
                raw = raw[..colon];

            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double end) ? end : null;
        }
    }

    /// <summary>Slider curve control points (including the start position). Empty for non-sliders.</summary>
    public List<Vector2> CurvePoints
    {
        get
        {
            var points = new List<Vector2> { new Vector2(X, Y) };
            if (!IsSlider || Extras.Length == 0)
                return points;

            foreach (string part in Extras[0].Split('|').Skip(1))
            {
                string[] xy = part.Split(':');
                if (xy.Length != 2)
                    continue;

                if (float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float px) &&
                    float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float py))
                    points.Add(new Vector2(px, py));
            }

            return points;
        }
    }

    public int RepeatCount => IsSlider && Extras.Length > 1 && int.TryParse(Extras[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) ? Math.Max(1, r) : 1;

    public double PixelLength => IsSlider && Extras.Length > 2 && double.TryParse(Extras[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double l) ? l : 0;
}

public sealed class BeatmapData
{
    public int Mode { get; set; }
    public string Title { get; set; } = "Unknown";
    public string Artist { get; set; } = "Unknown";
    public string Creator { get; set; } = "Unknown";
    public string Version { get; set; } = "Unknown";
    public string AudioFilename { get; set; } = string.Empty;

    /// <summary>Background artwork filename referenced by the [Events] section, if any.</summary>
    public string BackgroundFile { get; set; } = string.Empty;
    public float CircleSize { get; set; } = 4;
    public double SliderMultiplier { get; set; } = 1.4;
    public List<TimingPoint> TimingPoints { get; } = new List<TimingPoint>();
    public List<HitObjectData> HitObjects { get; } = new List<HitObjectData>();

    public SourceRuleset Ruleset => Mode switch
    {
        1 => SourceRuleset.Taiko,
        2 => SourceRuleset.Catch,
        3 => SourceRuleset.Mania,
        _ => SourceRuleset.Standard
    };

    public TimingPoint? TimingPointAt(double time)
    {
        TimingPoint? best = null;
        foreach (var tp in TimingPoints)
        {
            if (tp.Time > time)
                break;
            if (!tp.Inherited)
                best = tp;
        }

        return best;
    }

    public double SliderVelocityAt(double time)
    {
        double sv = 1.0;
        foreach (var tp in TimingPoints)
        {
            if (tp.Time > time)
                break;
            if (tp.Inherited)
                sv = tp.SliderVelocity;
        }

        return sv;
    }

    /// <summary>Duration of a slider in ms, using the osu! velocity formula.</summary>
    public double SliderDuration(HitObjectData obj)
    {
        var tp = TimingPointAt(obj.Time);
        double beatLength = tp?.BeatLength ?? 500;
        double velocity = 100.0 * SliderMultiplier * SliderVelocityAt(obj.Time);
        if (velocity <= 0 || obj.PixelLength <= 0)
            return 0;

        return obj.PixelLength * obj.RepeatCount * beatLength / velocity;
    }
}

/// <summary>
/// Parser for the osu! ".osu" beatmap text format (all four rulesets).
/// Defensive and culture-invariant; unknown fields are ignored.
/// </summary>
public static class OsuBeatmapParser
{
    public static BeatmapData Parse(string content)
    {
        var beatmap = new BeatmapData();
        string section = string.Empty;

        using var reader = new StringReader(content);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith("//"))
                continue;

            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                section = line[1..^1];
                continue;
            }

            switch (section)
            {
                case "General":
                    if (line.StartsWith("Mode:"))
                        beatmap.Mode = parse_int(line[5..]);
                    else if (line.StartsWith("AudioFilename:"))
                        beatmap.AudioFilename = line["AudioFilename:".Length..].Trim();
                    break;

                case "Metadata":
                    if (line.StartsWith("Title:"))
                        beatmap.Title = line[6..].Trim();
                    else if (line.StartsWith("Artist:"))
                        beatmap.Artist = line[7..].Trim();
                    else if (line.StartsWith("Creator:"))
                        beatmap.Creator = line[8..].Trim();
                    else if (line.StartsWith("Version:"))
                        beatmap.Version = line[8..].Trim();
                    break;

                case "Difficulty":
                    if (line.StartsWith("CircleSize:"))
                        beatmap.CircleSize = parse_float(line[11..]);
                    else if (line.StartsWith("SliderMultiplier:"))
                        beatmap.SliderMultiplier = parse_float(line[17..]);
                    break;

                case "TimingPoints":
                    parse_timing_point(line, beatmap);
                    break;

                case "HitObjects":
                    parse_hit_object(line, beatmap);
                    break;

                case "Events":
                    parse_event(line, beatmap);
                    break;
            }
        }

        beatmap.TimingPoints.Sort((a, b) => a.Time.CompareTo(b.Time));
        return beatmap;
    }

    private static void parse_timing_point(string line, BeatmapData beatmap)
    {
        string[] parts = line.Split(',');
        if (parts.Length < 2)
            return;

        if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double time))
            return;
        if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double beatLength))
            return;

        beatmap.TimingPoints.Add(new TimingPoint { Time = time, BeatLength = beatLength });
    }

    private static void parse_hit_object(string line, BeatmapData beatmap)
    {
        string[] parts = line.Split(',');
        if (parts.Length < 5)
            return;

        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x))
            return;
        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
            return;
        if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double time))
            return;
        if (!int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int type))
            return;

        int hitSound = parts.Length > 4 ? parse_int(parts[4]) : 0;

        beatmap.HitObjects.Add(new HitObjectData
        {
            X = x,
            Y = y,
            Time = time,
            Type = type,
            HitSound = hitSound,
            Extras = parts.Length > 5 ? parts[5..] : Array.Empty<string>()
        });
    }

    private static void parse_event(string line, BeatmapData beatmap)
    {
        // Background events look like: 0,0,"bg.jpg",0,0  or  Background,0,0,"bg.jpg"
        if (!line.StartsWith("0,0") && !line.StartsWith("Background"))
            return;

        int firstQuote = line.IndexOf('"');
        int lastQuote = line.LastIndexOf('"');
        if (firstQuote >= 0 && lastQuote > firstQuote)
            beatmap.BackgroundFile = line[(firstQuote + 1)..lastQuote];
    }

    private static int parse_int(string s) =>
        int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    private static float parse_float(string s) =>
        float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0;
}

/// <summary>
/// Approximates a slider's path as a polyline through its control points and provides
/// position lookups along it, including repeat bouncing. The true osu! curve
/// (bezier/catmull-rom) is approximated; this is deterministic and documented.
/// </summary>
public sealed class SliderPath
{
    private readonly List<Vector2> points;
    private readonly List<float> cumulative = new List<float>();
    private readonly float polylineLength;
    private readonly double pixelLength;

    public SliderPath(HitObjectData obj)
    {
        points = obj.CurvePoints;
        pixelLength = Math.Max(1.0, obj.PixelLength);

        float total = 0;
        cumulative.Add(0);
        for (int i = 1; i < points.Count; i++)
        {
            total += Vector2.Distance(points[i - 1], points[i]);
            cumulative.Add(total);
        }

        polylineLength = total;
    }

    /// <summary>Position at a travelled distance in osu! pixels, with repeat bouncing.</summary>
    public Vector2 PositionAt(double travelled, int repeatCount)
    {
        if (points.Count == 0)
            return Vector2.Zero;
        if (points.Count == 1 || polylineLength <= 0)
            return points[0];

        double legLength = pixelLength;
        int leg = (int)(travelled / legLength);
        double within = travelled - leg * legLength;

        // Odd legs run backwards along the path.
        double distanceInLeg = leg % 2 == 1 ? legLength - within : within;
        distanceInLeg = Math.Clamp(distanceInLeg, 0, legLength);

        // Scale from osu! pixel length onto the polyline length.
        float polyDistance = (float)(distanceInLeg / legLength * polylineLength);

        int idx = cumulative.BinarySearch(polyDistance);
        if (idx < 0)
            idx = ~idx - 1;
        idx = Math.Clamp(idx, 0, points.Count - 2);

        float segStart = cumulative[idx];
        float segLength = cumulative[idx + 1] - segStart;
        float t = segLength > 0 ? (polyDistance - segStart) / segLength : 0;

        return Vector2.Lerp(points[idx], points[idx + 1], t);
    }
}

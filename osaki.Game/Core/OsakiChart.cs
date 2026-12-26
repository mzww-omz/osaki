using System.Security.Cryptography;
using System.Text;

namespace osaki.Game.Core;

/// <summary>
/// A playable osaki chart: unified note events plus the metadata needed to present and play them.
/// Conversion is deterministic and versioned via <see cref="ConversionVersion"/>.
/// </summary>
public sealed class OsakiChart
{
    /// <summary>Bumped whenever the conversion pipeline changes in a way that alters output.</summary>
    public const int CurrentConversionVersion = 1;

    public int ConversionVersion { get; set; } = CurrentConversionVersion;

    public string Title { get; set; } = "Unknown";
    public string Artist { get; set; } = "Unknown";
    public string Creator { get; set; } = "Unknown";
    public string DifficultyName { get; set; } = "Unknown";
    public SourceRuleset Ruleset { get; set; }

    /// <summary>Audio file name relative to the beatmap directory. May be empty (silent chart).</summary>
    public string AudioFileName { get; set; } = string.Empty;

    /// <summary>Milliseconds of lead-in before the first event (audio starts at -LeadIn).</summary>
    public double LeadIn { get; set; } = 2000;

    /// <summary>Difficulty preset this chart was processed for.</summary>
    public string DifficultyPreset { get; set; } = "Normal";

    public List<OsakiEvent> Events { get; set; } = new List<OsakiEvent>();

    /// <summary>Beat timing points (time ms, beat length ms) for music-synchronised effects. May be empty.</summary>
    public List<(double Time, double BeatLength)> BeatTimes { get; set; } = new List<(double, double)>();

    public double EndTime
    {
        get
        {
            double end = 0;
            foreach (var e in Events)
                end = Math.Max(end, e.EndTime);
            return end;
        }
    }

    public OsakiChart Clone()
    {
        var clone = new OsakiChart
        {
            ConversionVersion = ConversionVersion,
            Title = Title,
            Artist = Artist,
            Creator = Creator,
            DifficultyName = DifficultyName,
            Ruleset = Ruleset,
            AudioFileName = AudioFileName,
            LeadIn = LeadIn,
            DifficultyPreset = DifficultyPreset,
            Events = Events.Select(e => e.Clone()).ToList(),
            BeatTimes = new List<(double, double)>(BeatTimes)
        };
        return clone;
    }

    /// <summary>
    /// Deterministic content hash over version + ordered events. Used to verify deterministic conversion.
    /// </summary>
    public string ComputeHash()
    {
        var sb = new StringBuilder();
        sb.Append(ConversionVersion).Append('|');
        foreach (var e in Events.OrderBy(e => e.Time).ThenBy(e => e.Angle))
        {
            sb.Append(e.Time.ToString("F3")).Append(',')
              .Append(e.Angle.ToString("F3")).Append(',')
              .Append((int)e.Type).Append(',')
              .Append(e.Duration.ToString("F3")).Append(',')
              .Append(e.EndAngle.ToString("F3")).Append(',')
              .Append(e.Strength.ToString("F3")).Append(',')
              .Append(e.GroupId).Append(';');

            if (e.Chain != null)
                foreach (var c in e.Chain)
                    sb.Append("c").Append(c.Time.ToString("F3")).Append(',').Append(c.Angle.ToString("F3")).Append(';');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash)[..16];
    }
}

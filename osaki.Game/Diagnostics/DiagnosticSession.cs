using System.Runtime.InteropServices;
using System.Text;
using osaki.Game.Configuration;
using osaki.Game.Core;
using osu.Framework;
using osu.Framework.Platform;

namespace osaki.Game.Diagnostics;

/// <summary>
/// Collects runtime measurements during a play session and exports a single
/// self-contained diagnostic report file. The report intentionally contains no
/// personal information and no imported audio or artwork contents — only technical
/// runtime data, configuration values and aggregated timing measurements, so the
/// owner can share one file when reporting an issue.
/// </summary>
public sealed class DiagnosticSession
{
    private readonly List<double> frameTimesMs = new List<double>();
    private const int max_samples = 7200;

    public double MaxClockDeviationMs { get; private set; }
    public double SumAngularError { get; private set; }
    public int AngularErrorCount { get; private set; }
    public int JudgementCount { get; private set; }
    public int PerfectCount { get; private set; }
    public int GoodCount { get; private set; }
    public int MissCount { get; private set; }
    public int MaxCombo { get; private set; }

    public void SampleFrame(double frameTimeMs, double clockDeviationMs)
    {
        if (frameTimesMs.Count < max_samples)
            frameTimesMs.Add(frameTimeMs);

        MaxClockDeviationMs = Math.Max(MaxClockDeviationMs, Math.Abs(clockDeviationMs));
    }

    public void SampleJudgement(JudgedEvent judged, int combo)
    {
        JudgementCount++;
        MaxCombo = Math.Max(MaxCombo, combo);

        switch (judged.Judgement)
        {
            case Judgement.Perfect: PerfectCount++; break;
            case Judgement.Good: GoodCount++; break;
            case Judgement.Miss: MissCount++; break;
        }

        if (judged.Event.Type is not (NoteType.Ribbon or NoteType.Spin))
        {
            SumAngularError += judged.AngularError;
            AngularErrorCount++;
        }
    }

    public string Export(Storage storage, OsakiConfigManager config, OsakiChart chart, DifficultyPreset preset, string extraNotes = "")
    {
        string dir = storage.GetFullPath("diagnostics", true);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"osaki-diagnostic-{DateTime.Now:yyyyMMdd-HHmmss}.txt");

        File.WriteAllText(path, BuildReport(config, chart, preset, extraNotes));
        return path;
    }

    public string BuildReport(OsakiConfigManager config, OsakiChart chart, DifficultyPreset preset, string extraNotes = "")
    {
        var sb = new StringBuilder();
        sb.AppendLine("osaki diagnostic report");
        sb.AppendLine("========================");
        sb.AppendLine($"generated:        {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"app version:      {typeof(OsakiGame).Assembly.GetName().Version}");
        sb.AppendLine($"framework:        osu!framework {typeof(osu.Framework.Game).Assembly.GetName().Version}");
        sb.AppendLine($"os:               {RuntimeInformation.OSDescription}");
        sb.AppendLine($"runtime:          {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"process arch:     {RuntimeInformation.ProcessArchitecture}");
        sb.AppendLine($"cpu cores:        {Environment.ProcessorCount}");
        sb.AppendLine($"conversion ver:   {chart.ConversionVersion}");
        sb.AppendLine();

        sb.AppendLine("configuration");
        sb.AppendLine("-------------");
        sb.AppendLine($"difficulty preset: {preset.Name}");
        sb.AppendLine($"visual preset:     {config.Get<string>(OsakiSetting.VisualPreset)}");
        sb.AppendLine($"keyboard speed:    {config.Get<double>(OsakiSetting.KeyboardSpeed):F0} deg/s");
        sb.AppendLine($"reduced effects:   {config.Get<bool>(OsakiSetting.ReducedEffects)}");
        sb.AppendLine($"reduced flashing:  {config.Get<bool>(OsakiSetting.ReducedFlashing)}");
        sb.AppendLine($"track volume:      {config.Get<double>(OsakiSetting.TrackVolume):F2}");
        sb.AppendLine();

        sb.AppendLine("chart (metadata only — no titles, artists or audio contents)");
        sb.AppendLine("--------------------------------------------------------------");
        sb.AppendLine($"ruleset:           {chart.Ruleset}");
        sb.AppendLine($"events:            {chart.Events.Count}");
        foreach (var group in chart.Events.GroupBy(e => e.Type).OrderBy(g => g.Key))
            sb.AppendLine($"  {group.Key,-8} {group.Count()}");
        sb.AppendLine($"chart end:         {chart.EndTime:F0} ms");
        sb.AppendLine();

        sb.AppendLine("performance");
        sb.AppendLine("-----------");
        if (frameTimesMs.Count > 0)
        {
            var sorted = frameTimesMs.OrderBy(t => t).ToList();
            double avg = frameTimesMs.Average();
            double p95 = sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.95))];
            sb.AppendLine($"frames sampled:    {frameTimesMs.Count}");
            sb.AppendLine($"frame time avg:    {avg:F2} ms ({1000.0 / avg:F1} fps)");
            sb.AppendLine($"frame time p95:    {p95:F2} ms");
            sb.AppendLine($"frame time max:    {sorted[^1]:F2} ms");
        }
        else
        {
            sb.AppendLine("frames sampled:    0");
        }

        sb.AppendLine($"max clock deviation: {MaxClockDeviationMs:F2} ms");
        sb.AppendLine();

        sb.AppendLine("gameplay");
        sb.AppendLine("--------");
        sb.AppendLine($"judgements:        {JudgementCount} (perfect {PerfectCount}, good {GoodCount}, miss {MissCount})");
        sb.AppendLine($"max combo:         {MaxCombo}");
        if (AngularErrorCount > 0)
            sb.AppendLine($"avg angular error: {SumAngularError / AngularErrorCount:F2} deg over {AngularErrorCount} instantaneous notes");

        if (!string.IsNullOrEmpty(extraNotes))
        {
            sb.AppendLine();
            sb.AppendLine("notes");
            sb.AppendLine("-----");
            sb.AppendLine(extraNotes);
        }

        return sb.ToString();
    }
}

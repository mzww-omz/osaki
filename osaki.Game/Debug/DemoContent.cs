namespace osaki.Game.Debug;

/// <summary>
/// Original demo content for the automated native run: a synthetic .osu chart and a
/// programmatically generated silent WAV. No copyrighted material is used.
/// Set OSAKI_DEMO=1 to run the scripted demo (import → autopilot play → results → screenshots).
/// </summary>
public static class DemoContent
{
    /// <summary>Generates a ~13 second standard-mode chart exercising Pulse, Burst, Ribbon, Spin and Echo.</summary>
    public static string GenerateDemoOsu()
    {
        var lines = new List<string>
        {
            "osu file format v14",
            "",
            "[General]",
            "AudioFilename:demo.wav",
            "Mode: 0",
            "",
            "[Metadata]",
            "Title:Osaki Demo",
            "Artist:Osaki",
            "Creator:osaki",
            "Version:Demo",
            "",
            "[Difficulty]",
            "CircleSize:4",
            "SliderMultiplier:1.4",
            "",
            "[TimingPoints]",
            "0,500,4,2,0,50,1,0",
            "",
            "[HitObjects]"
        };

        // Rotating circle stream: one pulse every 500ms, angle advancing 40 degrees.
        for (int i = 0; i < 16; i++)
        {
            double time = 1000 + i * 500;
            double angle = i * 40 * Math.PI / 180.0;
            int x = 256 + (int)(150 * Math.Cos(angle));
            int y = 192 + (int)(150 * Math.Sin(angle));

            // A simultaneous pair at t=4000 becomes a Burst.
            if (i == 6)
                lines.Add($"{x},{y},{time},1,0");
            lines.Add($"{x},{y},{time},1,0");
        }

        // Ribbon: slider at t=9500.
        lines.Add("256,192,9500,2,0,B|406:192,1,200");

        // Spin: spinner from t=10500 to t=12000.
        lines.Add("256,192,10500,8,0,12000");

        // Echo: repeating slider at t=12500 (3 repeats).
        lines.Add("256,192,12500,2,0,B|356:292,3,100");

        return string.Join("\n", lines);
    }

    /// <summary>Writes a minimal 16-bit mono silent WAV file.</summary>
    public static void WriteSilentWav(string path, double seconds = 20.0, int sampleRate = 44100)
    {
        int samples = (int)(seconds * sampleRate);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF".ToCharArray());
        writer.Write(36 + samples * 2);
        writer.Write("WAVE".ToCharArray());
        writer.Write("fmt ".ToCharArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data".ToCharArray());
        writer.Write(samples * 2);
        writer.Write(new byte[samples * 2]);
    }
}

// ── Phase B verification fixtures ─────────────────────────────────────────────

public sealed record ShowcaseMarker(string Label, double TimeMs);

public static partial class DemoContentPhaseB
{
    private const string Header = """
        osu file format v14

        [General]
        AudioFilename:demo.wav
        Mode: {0}

        [Metadata]
        Title:Osaki Verification
        Artist:Osaki
        Creator:osaki
        Version:{1}

        [Difficulty]
        CircleSize:{2}
        SliderMultiplier:1.4

        [TimingPoints]
        0,500,4,2,0,50,1,0

        [HitObjects]
        """;

    /// <summary>Rich ~10s original fixture per source ruleset for headless playthroughs.</summary>
    public static string GenerateRulesetFixture(Core.SourceRuleset ruleset)
    {
        var objects = new List<string>();

        switch (ruleset)
        {
            case Core.SourceRuleset.Standard:
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * 45 * Math.PI / 180.0;
                    objects.Add($"{256 + (int)(150 * Math.Cos(angle))},{192 + (int)(150 * Math.Sin(angle))},{1000 + i * 500},1,0");
                }
                objects.Add("256,192,5000,2,0,B|406:192,1,200");       // ribbon
                objects.Add("256,192,6500,8,0,8000");                  // spin
                objects.Add("256,192,8500,1,0");                       // simultaneous pair → burst
                objects.Add("306,192,8500,1,0");
                objects.Add("256,192,9500,2,0,B|356:292,3,100");       // echo
                break;

            case Core.SourceRuleset.Taiko:
                for (int i = 0; i < 8; i++)
                {
                    int type = i % 2 == 0 ? 1 : 2;
                    objects.Add($"256,192,{1000 + i * 400},{type},0");
                }
                objects.Add("256,192,4500,1,4");                       // big don → burst
                objects.Add("256,192,5000,8,0,7000");                  // drumroll → stream
                objects.Add("256,192,7500,2,4");                       // big kat → burst
                objects.Add("256,192,8000,1,0");
                break;

            case Core.SourceRuleset.Catch:
                for (int i = 0; i < 6; i++)
                    objects.Add($"{80 + i * 70},192,{1000 + i * 400},1,0");
                objects.Add("100,192,3500,2,0,B|400:192,1,100");       // short juice stream → stream
                objects.Add("100,192,5000,2,0,B|420:192,1,500");       // long juice stream → ribbon
                objects.Add("100,192,7500,8,0,9000");                  // banana → spin
                break;

            case Core.SourceRuleset.Mania:
                for (int i = 0; i < 4; i++)
                    objects.Add($"{64 + i * 128},192,{1000 + i * 400},1,0");
                objects.Add("64,192,3000,1,0");                        // chord → burst
                objects.Add("192,192,3000,1,0");
                objects.Add("320,192,3500,128,0,5000:0");              // hold → ribbon
                for (int i = 0; i < 4; i++)
                    objects.Add($"{448 - i * 128},192,{5500 + i * 400},1,0");
                objects.Add("64,192,7500,1,0");                        // chord → burst
                objects.Add("128,192,7500,1,0");
                objects.Add("256,192,7500,1,0");
                break;
        }

        int mode = ruleset switch
        {
            Core.SourceRuleset.Standard => 0,
            Core.SourceRuleset.Taiko => 1,
            Core.SourceRuleset.Catch => 2,
            Core.SourceRuleset.Mania => 3,
            _ => 0
        };

        return string.Format(Header, mode, ruleset, 4) + "\n" + string.Join("\n", objects);
    }

    /// <summary>
    /// Standard-mode showcase with each convertible note type isolated in time,
    /// plus a dense final section. Markers give screenshot times.
    /// </summary>
    public static (string Osu, List<ShowcaseMarker> Markers) GenerateShowcaseStandard()
    {
        var objects = new List<string>
        {
            "406,192,2000,1,0",                                    // pulse (angle 0)
            "256,192,4000,1,0",                                    // simultaneous pair → burst
            "306,192,4000,1,0",
            "256,192,6000,2,0,B|406:292,1,200",                    // ribbon
            "256,192,8000,8,0,9500",                               // spin
            "256,192,11000,2,0,B|356:292,3,100"                    // echo
        };

        // Dense section: 12 circles every 150ms rotating around the field.
        for (int i = 0; i < 12; i++)
        {
            double angle = i * 30 * Math.PI / 180.0;
            objects.Add($"{256 + (int)(150 * Math.Cos(angle))},{192 + (int)(150 * Math.Sin(angle))},{13000 + i * 150},1,0");
        }

        var markers = new List<ShowcaseMarker>
        {
            new("pulse", 2000),
            new("burst", 4000),
            new("ribbon", 6600),
            new("spin", 8700),
            new("echo", 11400),
            new("dense", 13900)
        };

        return (string.Format(Header, 0, "Showcase", 4) + "\n" + string.Join("\n", objects), markers);
    }

    /// <summary>Taiko showcase isolating the Stream note type (drumroll).</summary>
    public static (string Osu, List<ShowcaseMarker> Markers) GenerateShowcaseTaiko()
    {
        var objects = new List<string>
        {
            "256,192,1000,1,0",
            "256,192,1500,2,0",
            "256,192,2000,1,4",      // burst
            "256,192,3000,8,0,6000", // drumroll → stream
            "256,192,6500,1,0",
            "256,192,7000,2,0"
        };

        var markers = new List<ShowcaseMarker>
        {
            new("stream", 4500),
            new("taiko-burst", 2000)
        };

        return (string.Format(Header, 1, "ShowcaseTaiko", 4) + "\n" + string.Join("\n", objects), markers);
    }

    /// <summary>Short chart for gameplay-to-results transition frame capture.</summary>
    public static string GenerateShortChart()
    {
        var objects = new List<string>
        {
            "406,192,1000,1,0",
            "256,106,1800,1,0",
            "106,192,2600,1,0",
            "256,192,3400,1,0",
            "306,192,3400,1,0",
            "256,192,4200,2,0,B|406:192,1,200"
        };

        return string.Format(Header, 0, "Short", 4) + "\n" + string.Join("\n", objects);
    }
}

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

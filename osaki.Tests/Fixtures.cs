namespace osaki.Tests;

/// <summary>
/// Original, hand-written test fixtures. No copyrighted songs, beatmaps or artwork are used:
/// these are minimal synthetic .osu files and a programmatically generated silent WAV.
/// </summary>
public static class Fixtures
{
    public const string StandardOsu = """
        osu file format v14

        [General]
        AudioFilename:silent.wav
        Mode: 0

        [Metadata]
        Title:Fixture Song
        Artist:Fixture Artist
        Creator:osaki tests
        Version:Std Test

        [Difficulty]
        CircleSize:4
        SliderMultiplier:1.4

        [TimingPoints]
        0,500,4,2,0,50,1,0

        [HitObjects]
        256,192,1000,1,0
        356,192,1500,1,0
        256,192,2000,2,0,B|356:192,1,100
        256,192,3000,8,0,4000
        256,192,5000,1,0
        300,192,5000,1,0
        """;

    public const string TaikoOsu = """
        osu file format v14

        [General]
        AudioFilename:silent.wav
        Mode: 1

        [Metadata]
        Title:Fixture Song
        Artist:Fixture Artist
        Creator:osaki tests
        Version:Taiko Test

        [Difficulty]
        CircleSize:4
        SliderMultiplier:1.4

        [TimingPoints]
        0,500,4,2,0,50,1,0

        [HitObjects]
        256,192,1000,1,0
        256,192,1500,2,0
        256,192,2000,1,4
        256,192,3000,8,0,4000
        """;

    public const string CatchOsu = """
        osu file format v14

        [General]
        AudioFilename:silent.wav
        Mode: 2

        [Metadata]
        Title:Fixture Song
        Artist:Fixture Artist
        Creator:osaki tests
        Version:Catch Test

        [Difficulty]
        CircleSize:4
        SliderMultiplier:1.4

        [TimingPoints]
        0,500,4,2,0,50,1,0

        [HitObjects]
        100,192,1000,1,0
        300,192,1500,2,0,B|400:192,1,100
        100,192,3000,8,0,4000
        """;

    public const string ManiaOsu = """
        osu file format v14

        [General]
        AudioFilename:silent.wav
        Mode: 3

        [Metadata]
        Title:Fixture Song
        Artist:Fixture Artist
        Creator:osaki tests
        Version:Mania Test

        [Difficulty]
        CircleSize:4
        SliderMultiplier:1.4

        [TimingPoints]
        0,500,4,2,0,50,1,0

        [HitObjects]
        64,192,1000,1,0
        128,192,1000,1,0
        192,192,1500,1,0
        320,192,2000,128,0,3000:0
        """;

    /// <summary>Writes a minimal 16-bit mono silent WAV file (original silent fixture).</summary>
    public static void WriteSilentWav(string path, double seconds = 5.0, int sampleRate = 44100)
    {
        int samples = (int)(seconds * sampleRate);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF".ToCharArray());
        writer.Write(36 + samples * 2);
        writer.Write("WAVE".ToCharArray());
        writer.Write("fmt ".ToCharArray());
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // mono
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data".ToCharArray());
        writer.Write(samples * 2);
        writer.Write(new byte[samples * 2]);
    }
}

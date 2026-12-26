using osuTK.Graphics;

namespace osaki.Game.UI;

/// <summary>
/// osaki's visual identity: dark, cool-toned, minimal. Thin geometric lines,
/// high contrast between interactive elements and the background.
/// </summary>
public static class OsakiColours
{
    public static readonly Color4 Background = new Color4(0x0B, 0x0E, 0x14, 0xFF);
    public static readonly Color4 Surface = new Color4(0x11, 0x16, 0x20, 0xFF);
    public static readonly Color4 Ring = new Color4(0x2A, 0x33, 0x44, 0xFF);
    public static readonly Color4 RingBright = new Color4(0x3B, 0x4A, 0x63, 0xFF);

    public static readonly Color4 Text = new Color4(0xE2, 0xE8, 0xF0, 0xFF);
    public static readonly Color4 TextDim = new Color4(0x64, 0x74, 0x8B, 0xFF);

    public static readonly Color4 Accent = new Color4(0x67, 0xE8, 0xF9, 0xFF);
    public static readonly Color4 Paddle = new Color4(0xE2, 0xE8, 0xF0, 0xFF);

    public static readonly Color4 Perfect = new Color4(0x7D, 0xF9, 0xFF, 0xFF);
    public static readonly Color4 Good = new Color4(0xFB, 0xBF, 0x24, 0xFF);
    public static readonly Color4 Miss = new Color4(0xF8, 0x71, 0x71, 0xFF);

    // Secondary per-type tints. Geometry and animation remain the primary distinction.
    public static readonly Color4 Pulse = new Color4(0xE2, 0xE8, 0xF0, 0xFF);
    public static readonly Color4 Stream = new Color4(0x94, 0xA3, 0xB8, 0xFF);
    public static readonly Color4 Ribbon = new Color4(0x67, 0xE8, 0xF9, 0xFF);
    public static readonly Color4 Burst = new Color4(0xFB, 0xBF, 0x24, 0xFF);
    public static readonly Color4 Spin = new Color4(0xC0, 0x84, 0xFC, 0xFF);
    public static readonly Color4 Echo = new Color4(0x34, 0xD3, 0x99, 0xFF);
}

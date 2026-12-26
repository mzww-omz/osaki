using osu.Framework.Configuration;
using osu.Framework.Platform;

namespace osaki.Game.Configuration;

public enum OsakiSetting
{
    KeyboardSpeed,
    ReducedEffects,
    ReducedFlashing,
    PreferredDifficulty,
    TrackVolume,
    VisualPreset
}

public enum VisualPreset
{
    Minimal,
    Reactive,
    Immersive
}

public class OsakiConfigManager : IniConfigManager<OsakiSetting>
{
    public OsakiConfigManager(Storage storage)
        : base(storage)
    {
    }

    protected override void InitialiseDefaults()
    {
        SetDefault(OsakiSetting.KeyboardSpeed, 360.0, 60, 1440); // degrees per second
        SetDefault(OsakiSetting.ReducedEffects, false);
        SetDefault(OsakiSetting.ReducedFlashing, false);
        SetDefault(OsakiSetting.PreferredDifficulty, "Normal");
        SetDefault(OsakiSetting.TrackVolume, 0.8, 0, 1);
        SetDefault(OsakiSetting.VisualPreset, nameof(VisualPreset.Reactive));
    }
}

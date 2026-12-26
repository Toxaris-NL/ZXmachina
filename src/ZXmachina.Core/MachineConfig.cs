using ZXmachina.Core.Video;

namespace ZXmachina.Core;

/// <summary>Configuration for <see cref="Machine"/>.</summary>
public sealed class MachineConfig
{
    public BorderPreset Border { get; init; } = BorderPreset.Normal;
    public byte PaletteNormal { get; init; } = 0xD7;
    public byte PaletteBright { get; init; } = 0xFF;
}

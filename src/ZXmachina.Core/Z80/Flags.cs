namespace ZXmachina.Core.Z80;

/// <summary>Bit masks of the F register.</summary>
public static class Flags
{
    public const byte C = 0x01;
    public const byte N = 0x02;
    public const byte PV = 0x04;

    /// <summary>Undocumented bit 3.</summary>
    public const byte X = 0x08;
    public const byte H = 0x10;

    /// <summary>Undocumented bit 5.</summary>
    public const byte Y = 0x20;
    public const byte Z = 0x40;
    public const byte S = 0x80;
}

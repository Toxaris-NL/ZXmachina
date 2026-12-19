namespace ZXmachina.Core;

/// <summary>Machine timing constants (48K). See docs/reference/spectrum48k.md.</summary>
public static class Timing
{
    public const int TStatesPerLine = 224;
    public const int LinesPerFrame48K = 312;

    /// <summary>T-states per frame on the 48K Spectrum (224 x 312).</summary>
    public const int TStatesPerFrame48K = TStatesPerLine * LinesPerFrame48K;
}

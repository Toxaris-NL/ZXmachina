namespace ZXmachina.Core.Video;

/// <summary>
/// 16-entry ZX Spectrum colour palette in <c>0xAARRGGBB</c> (<c>Bgra8888</c> on little-endian) format.
/// </summary>
public sealed class Palette
{
    private readonly uint[] _colors = new uint[16];

    public Palette(byte normalIntensity = 0xD7, byte brightIntensity = 0xFF)
    {
        for (int i = 0; i < 16; i++)
        {
            byte intensity = (i & 8) != 0 ? brightIntensity : normalIntensity;
            byte r = (i & 2) != 0 ? intensity : (byte)0;
            byte g = (i & 4) != 0 ? intensity : (byte)0;
            byte b = (i & 1) != 0 ? intensity : (byte)0;
            _colors[i] = 0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | b;
        }
    }

    /// <summary>Returns the <c>0xAARRGGBB</c> colour for palette index 0..15.</summary>
    public uint this[int index] => _colors[index & 0x0F];
}

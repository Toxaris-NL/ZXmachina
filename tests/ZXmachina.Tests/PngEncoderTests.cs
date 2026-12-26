using System.Buffers.Binary;
using ZXmachina.Control;

namespace ZXmachina.Tests;

public class PngEncoderTests
{
    [Fact]
    public void EncodesValidPngHeaderAndDimensions()
    {
        uint[] pixels = [0xFFFF0000u, 0xFF00FF00u, 0xFF0000FFu, 0xFFFFFFFFu];
        byte[] png = PngEncoder.Encode(pixels, 2, 2);

        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], png[..8]);
        Assert.Equal("IHDR"u8.ToArray(), png[12..16]);
        Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
        Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
        Assert.Equal("IEND"u8.ToArray(), png[^8..^4]);
    }
}

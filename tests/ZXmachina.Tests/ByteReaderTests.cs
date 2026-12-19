using ZXmachina.Formats;

namespace ZXmachina.Tests;

public class ByteReaderTests
{
    [Fact]
    public void ReadsLittleEndianAndBoundsChecks()
    {
        byte[] data = [0x34, 0x12, 0xFF];
        var ok = Read(data);
        Assert.Equal(0x1234, ok.u16);
        Assert.Equal(0xFF, ok.b);

        var ex = Assert.Throws<ZxFormatException>(() =>
        {
            var r = new ByteReader(data);
            r.U16("w");
            r.U8("b");
            r.U8("overrun");
        });
        Assert.Equal(FormatErrorKind.Truncated, ex.Kind);
    }

    [Fact]
    public void U24ReadsThreeBytes()
    {
        var r = new ByteReader(new byte[] { 0x01, 0x02, 0x03 });
        Assert.Equal(0x030201, r.U24("len"));
    }

    private static (ushort u16, byte b) Read(byte[] data)
    {
        var r = new ByteReader(data);
        return (r.U16("w"), r.U8("b"));
    }
}

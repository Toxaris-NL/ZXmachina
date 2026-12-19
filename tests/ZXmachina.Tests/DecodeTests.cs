using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

public class DecodeTests
{
    [Theory]
    [InlineData(0x00, 0, 0, 0, 0, 0)]
    [InlineData(0x76, 1, 6, 6, 3, 0)]
    [InlineData(0xCB, 3, 1, 3, 0, 1)]
    [InlineData(0xFF, 3, 7, 7, 3, 1)]
    public void ExtractsBitFields(byte op, int x, int y, int z, int p, int q)
    {
        Assert.Equal(x, Decode.X(op));
        Assert.Equal(y, Decode.Y(op));
        Assert.Equal(z, Decode.Z(op));
        Assert.Equal(p, Decode.P(op));
        Assert.Equal(q, Decode.Q(op));
    }

    [Fact]
    public void ImModesMatchZ80Table()
    {
        byte[] expected = [0, 0, 1, 2, 0, 0, 1, 2];
        Assert.Equal(expected, Decode.ImModes.ToArray());
    }
}

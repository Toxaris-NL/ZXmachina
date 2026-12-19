using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

public class FlatBusTests
{
    [Fact]
    public void ReadWriteRoundTrip()
    {
        var bus = new FlatBus();
        bus.Write(0x1234, 0xAB);
        Assert.Equal(0xAB, bus.Read(0x1234));
        bus.Tick(4);
        Assert.Equal(4, bus.TStates);
    }

    [Fact]
    public void UnclaimedPortReadsFF()
    {
        Assert.Equal(0xFF, new FlatBus().PortIn(0x00FF));
    }

    [Fact]
    public void FrameLengthIs69888()
    {
        Assert.Equal(69_888, Timing.TStatesPerFrame48K);
    }

    [Fact]
    public void FlagsAreDistinctBits()
    {
        var all = Flags.C | Flags.N | Flags.PV | Flags.X | Flags.H | Flags.Y | Flags.Z | Flags.S;
        Assert.Equal(0xFF, all);
    }

    [Fact]
    public void RegsCopyIsASnapshot()
    {
        var a = new Regs { PC = 0x1234 };
        var b = a;
        b.PC = 0x4321;
        Assert.Equal(0x1234, a.PC);
    }
}

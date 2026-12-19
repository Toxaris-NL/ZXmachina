using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

public class AluTests
{
    [Fact]
    public void AddSetsCarryHalfCarryAndOverflow()
    {
        byte r = Alu.Add(0x7F, 0x01, false, out byte f);
        Assert.Equal(0x80, r);
        Assert.Equal(Flags.S | Flags.H | Flags.PV, f);

        byte r2 = Alu.Add(0xFF, 0x01, false, out byte f2);
        Assert.Equal(0x00, r2);
        Assert.Equal(Flags.Z | Flags.H | Flags.C, f2);
    }

    [Fact]
    public void CpTakesXyFromOperandNotResult()
    {
        Alu.Cp(0x28, 0x00, out byte f);
        Assert.Equal(Flags.N, f & (Flags.X | Flags.Y | Flags.N));

        Alu.Cp(0x00, 0x28, out byte f2);
        Assert.Equal(Flags.X | Flags.Y | Flags.N, f2 & (Flags.X | Flags.Y | Flags.N));
    }

    [Fact]
    public void IncAndDecPreserveCarry()
    {
        byte inc = Alu.Inc(0x7F, Flags.C, out byte fInc);
        Assert.Equal(0x80, inc);
        Assert.Equal(Flags.S | Flags.H | Flags.PV | Flags.C, fInc);

        byte dec = Alu.Dec(0x80, Flags.C, out byte fDec);
        Assert.Equal(0x7F, dec);
        Assert.Equal(Flags.H | Flags.PV | Flags.N | Flags.X | Flags.Y | Flags.C, fDec);
    }

    [Fact]
    public void SllSetsBitZero()
    {
        byte r = Alu.Rotate(6, 0x80, 0, out byte f);
        Assert.Equal(0x01, r);
        Assert.Equal(Flags.C, f);
    }

    [Fact]
    public void DaaHandlesAdditionAndSubtraction()
    {
        byte sum = Alu.Add(0x15, 0x27, false, out byte fSum);
        byte bcd = Alu.Daa(sum, fSum, out byte fBcd);
        Assert.Equal(0x42, bcd);
        Assert.Equal(0, fBcd & Flags.C);

        byte diff = Alu.Sub(0x42, 0x27, false, out byte fDiff);
        byte bcdDiff = Alu.Daa(diff, fDiff, out byte fBcdDiff);
        Assert.Equal(0x15, bcdDiff);
        Assert.Equal(Flags.N, fBcdDiff & Flags.N);
    }
}

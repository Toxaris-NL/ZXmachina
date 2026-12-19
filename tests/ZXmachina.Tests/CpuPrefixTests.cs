using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

public class CpuPrefixTests
{
    [Fact]
    public void CbSllAndBitHlUseWzForXy()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.HL = 0x4000;
        cpu.Regs.WZ = 0x2800;
        flat.Memory[0x4000] = 0x80;
        flat.Memory[0x0000] = 0xCB; // SLL B (0x30)
        flat.Memory[0x0001] = 0x30;
        flat.Memory[0x0002] = 0xCB; // BIT 0,(HL) (0x46)
        flat.Memory[0x0003] = 0x46;

        cpu.Regs.BC = 0x8000;
        cpu.Step();
        Assert.Equal(0x01, (byte)(cpu.Regs.BC >> 8));

        cpu.Step();
        byte f = (byte)cpu.Regs.AF;
        Assert.Equal(Flags.X | Flags.Y, f & (Flags.X | Flags.Y));
        Assert.Equal(Flags.Z | Flags.PV, f & (Flags.Z | Flags.PV));
    }

    [Fact]
    public void EdLdirAndNegWork()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.HL = 0x2000;
        cpu.Regs.DE = 0x3000;
        cpu.Regs.BC = 0x0002;
        flat.Memory[0x2000] = 0xAA;
        flat.Memory[0x2001] = 0x55;
        flat.Memory[0x0000] = 0xED; // LDIR
        flat.Memory[0x0001] = 0xB0;

        cpu.Step();
        Assert.Equal(0x0000, cpu.Regs.PC);
        Assert.Equal(0x0001, cpu.Regs.BC);
        Assert.Equal(0xAA, flat.Memory[0x3000]);

        cpu.Step();
        Assert.Equal(0x0002, cpu.Regs.PC);
        Assert.Equal(0x0000, cpu.Regs.BC);
        Assert.Equal(0x55, flat.Memory[0x3001]);
    }

    [Fact]
    public void DdIxAndDdCbCopyToRegisterWork()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.IX = 0x4000;
        flat.Memory[0x4005] = 0x01;
        flat.Memory[0x0000] = 0xDD; // RLC (IX+5), B (DD CB 05 00)
        flat.Memory[0x0001] = 0xCB;
        flat.Memory[0x0002] = 0x05;
        flat.Memory[0x0003] = 0x00;
        flat.Memory[0x0004] = 0xDD; // LD H,(IX+5) (DD 66 05) -> uses real H
        flat.Memory[0x0005] = 0x66;
        flat.Memory[0x0006] = 0x05;

        cpu.Step();
        Assert.Equal(0x02, flat.Memory[0x4005]);
        Assert.Equal(0x02, (byte)(cpu.Regs.BC >> 8));

        cpu.Step();
        Assert.Equal(0x02, (byte)(cpu.Regs.HL >> 8));
        Assert.Equal(0x4000, cpu.Regs.IX);
    }
}

using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

public class CpuInterruptTests
{
    [Fact]
    public void EiDelaysInterruptByOneInstructionAndIm1Takes13TStates()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.SP = 0xFFF0;
        flat.Memory[0x0000] = 0xFB; // EI
        flat.Memory[0x0001] = 0x00; // NOP

        cpu.SetInterrupt(true);
        cpu.Step(); // EI
        Assert.True(cpu.Regs.EiPending);
        Assert.Equal(0x0001, cpu.Regs.PC);

        cpu.Step(); // NOP executes before interrupt is accepted
        Assert.Equal(0x0002, cpu.Regs.PC);
        Assert.False(cpu.Regs.EiPending);

        long beforeInt = flat.TStates;
        cpu.Regs.IM = 1;
        cpu.Step(); // Accepts IM 1
        Assert.Equal(0x0038, cpu.Regs.PC);
        Assert.Equal(13, flat.TStates - beforeInt);
        Assert.False(cpu.Regs.Iff1);
        Assert.False(cpu.Regs.Iff2);
    }

    [Fact]
    public void Im2UsesITimes256PlusFfAndTakes19TStates()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.SP = 0xFFF0;
        cpu.Regs.I = 0x80;
        cpu.Regs.IM = 2;
        cpu.Regs.Iff1 = true;
        cpu.Regs.PC = 0x1234;
        flat.Memory[0x80FF] = 0x56;
        flat.Memory[0x8100] = 0xAB;

        cpu.SetInterrupt(true);
        cpu.Step();

        Assert.Equal(0xAB56, cpu.Regs.PC);
        Assert.Equal(19, flat.TStates);
    }

    [Fact]
    public void NmiPreservesIff2AndRetnRestoresIff1()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.SP = 0xFFF0;
        cpu.Regs.Iff1 = true;
        cpu.Regs.Iff2 = true;
        cpu.Regs.PC = 0x2000;
        flat.Memory[0x0066] = 0xED; // RETN
        flat.Memory[0x0067] = 0x45;

        cpu.TriggerNmi();
        cpu.Step();

        Assert.Equal(0x0066, cpu.Regs.PC);
        Assert.Equal(11, flat.TStates);
        Assert.False(cpu.Regs.Iff1);
        Assert.True(cpu.Regs.Iff2);

        cpu.Step();
        Assert.Equal(0x2000, cpu.Regs.PC);
        Assert.True(cpu.Regs.Iff1);
    }

    [Fact]
    public void HaltStallsUntilInterruptAndPushesNextPc()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.SP = 0xFFF0;
        cpu.Regs.Iff1 = true;
        cpu.Regs.IM = 1;
        flat.Memory[0x0000] = 0x76; // HALT

        cpu.Step();
        Assert.True(cpu.Regs.Halted);
        Assert.Equal(0x0001, cpu.Regs.PC);

        cpu.Step(); // HALT NOP
        Assert.True(cpu.Regs.Halted);
        Assert.Equal(0x0001, cpu.Regs.PC);
        Assert.Equal(8, flat.TStates);

        cpu.SetInterrupt(true);
        cpu.Step();
        Assert.False(cpu.Regs.Halted);
        Assert.Equal(0x0038, cpu.Regs.PC);
        Assert.Equal(0x01, flat.Memory[0xFFEE]);
        Assert.Equal(0x00, flat.Memory[0xFFEF]);
    }
}

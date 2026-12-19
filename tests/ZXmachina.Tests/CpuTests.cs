using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

internal readonly struct FlatBusRef(FlatBus bus) : IBus
{
    public FlatBus Inner { get; } = bus;

    public byte Read(ushort address) => Inner.Read(address);

    public void Write(ushort address, byte value) => Inner.Write(address, value);

    public byte PortIn(ushort port) => Inner.PortIn(port);

    public void PortOut(ushort port, byte value) => Inner.PortOut(port, value);

    public void Tick(int tStates) => Inner.Tick(tStates);
}

public class CpuTests
{
    [Fact]
    public void NopTakes4TStatesAndPreservesRBit7()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.PC = 0x1000;
        cpu.Regs.R = 0xFF;
        flat.Memory[0x1000] = 0x00; // NOP

        cpu.Step();

        Assert.Equal(0x1001, cpu.Regs.PC);
        Assert.Equal(0x80, cpu.Regs.R);
        Assert.Equal(4, flat.TStates);
    }

    [Fact]
    public void LdAndAddImmediateExecuteCorrectly()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        flat.Memory[0x0000] = 0x3E; // LD A, 0x10
        flat.Memory[0x0001] = 0x10;
        flat.Memory[0x0002] = 0xC6; // ADD A, 0x25
        flat.Memory[0x0003] = 0x25;

        cpu.Step();
        cpu.Step();

        Assert.Equal(0x35, (byte)(cpu.Regs.AF >> 8));
        Assert.Equal(0x0004, cpu.Regs.PC);
        Assert.Equal(14, flat.TStates);
    }

    [Fact]
    public void CallAndRetUseStackAndSetWz()
    {
        var flat = new FlatBus();
        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.SP = 0xFFF0;
        flat.Memory[0x0000] = 0xCD; // CALL 0x1234
        flat.Memory[0x0001] = 0x34;
        flat.Memory[0x0002] = 0x12;
        flat.Memory[0x1234] = 0xC9; // RET

        cpu.Step();
        Assert.Equal(0x1234, cpu.Regs.PC);
        Assert.Equal(0xFFEE, cpu.Regs.SP);
        Assert.Equal(17, flat.TStates);

        cpu.Step();
        Assert.Equal(0x0003, cpu.Regs.PC);
        Assert.Equal(0xFFF0, cpu.Regs.SP);
        Assert.Equal(0x0003, cpu.Regs.WZ);
        Assert.Equal(27, flat.TStates);
    }
}

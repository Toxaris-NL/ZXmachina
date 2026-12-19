namespace ZXmachina.Core;

/// <summary>A flat 64K bus with no timing model. For unit tests and the CP/M harness for zexdoc/zexall.</summary>
public sealed class FlatBus : IBus
{
    public byte[] Memory { get; } = new byte[65536];

    /// <summary>Total T-states ticked or implied by accesses (only <see cref="Tick"/> adds to it here).</summary>
    public long TStates { get; private set; }

    public byte Read(ushort address) => Memory[address];

    public void Write(ushort address, byte value) => Memory[address] = value;

    public byte PortIn(ushort port) => 0xFF;

    public void PortOut(ushort port, byte value)
    {
    }

    public void Tick(int tStates) => TStates += tStates;
}

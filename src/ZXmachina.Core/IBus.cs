namespace ZXmachina.Core;

/// <summary>
/// The bus: the only way the CPU touches memory, I/O and time.
/// Implementations account for T-states (and later contention and the floating bus).
/// Debugger access never goes through this interface; it uses Peek/Poke on the machine.
/// The CPU is generic over this interface with a struct constraint so calls are devirtualised
/// (see docs/CSHARP_NOTES.md).
/// </summary>
public interface IBus
{
    /// <summary>Memory read (opcode fetches use this too).</summary>
    byte Read(ushort address);

    void Write(ushort address, byte value);

    byte PortIn(ushort port);

    void PortOut(ushort port, byte value);

    /// <summary>Internal cycles that do not touch the bus.</summary>
    void Tick(int tStates);

    /// <summary>
    /// Contention hook: called before an access to <paramref name="address"/> that takes
    /// <paramref name="tStates"/> cycles. No-op until contention is implemented (milestone 14),
    /// but the CPU must call it.
    /// </summary>
    void Contend(ushort address, int tStates)
    {
    }
}

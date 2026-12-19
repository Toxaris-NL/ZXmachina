namespace ZXmachina.Core.Z80;

/// <summary>
/// Complete architectural register state, including hidden registers that matter for accuracy.
/// A struct, so copying it is a snapshot. Milestone 1 fills in the CPU that uses it.
/// </summary>
public struct Regs
{
    public ushort AF;
    public ushort BC;
    public ushort DE;
    public ushort HL;
    public ushort AF2;
    public ushort BC2;
    public ushort DE2;
    public ushort HL2;
    public ushort IX;
    public ushort IY;
    public ushort SP;
    public ushort PC;
    public byte I;
    public byte R;

    /// <summary>Hidden WZ / MEMPTR register.</summary>
    public ushort WZ;

    public bool Iff1;
    public bool Iff2;

    /// <summary>Interrupt mode 0..2.</summary>
    public byte IM;

    public bool Halted;

    /// <summary>Q factor: F after an instruction that modified F, else 0 (needed for SCF/CCF X/Y behaviour).</summary>
    public byte Q;

    /// <summary>True right after EI so that no interrupt is accepted before the next instruction.</summary>
    public bool EiPending;
}

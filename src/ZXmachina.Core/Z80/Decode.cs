using System.Runtime.CompilerServices;

namespace ZXmachina.Core.Z80;

/// <summary>
/// Bit-field decoding helpers and shared tables used by both <see cref="Cpu{TBus}"/> and <see cref="Disassembler"/>.
/// See docs/reference/z80.md.
/// </summary>
public static class Decode
{
    /// <summary>Top two bits (bits 7..6): instruction group.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int X(byte op) => op >> 6;

    /// <summary>Middle three bits (bits 5..3): ALU op, rotation, bit index, condition, or destination register.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Y(byte op) => (op >> 3) & 7;

    /// <summary>Bottom three bits (bits 2..0): source register or subgroup.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Z(byte op) => op & 7;

    /// <summary>Register-pair index (bits 5..4).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int P(byte op) => (op >> 4) & 3;

    /// <summary>Bit 3 selector (y &amp; 1).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Q(byte op) => (op >> 3) & 1;

    /// <summary>Interrupt mode table indexed by y (0..7) for ED 0x46..0x7E.</summary>
    public static ReadOnlySpan<byte> ImModes => [0, 0, 1, 2, 0, 0, 1, 2];

    internal static readonly string[] Reg8Names = ["B", "C", "D", "E", "H", "L", "(HL)", "A"];
    internal static readonly string[] Reg8NamesIx = ["B", "C", "D", "E", "IXH", "IXL", "(IX+d)", "A"];
    internal static readonly string[] Reg8NamesIy = ["B", "C", "D", "E", "IYH", "IYL", "(IY+d)", "A"];

    internal static readonly string[] Reg16SpNames = ["BC", "DE", "HL", "SP"];
    internal static readonly string[] Reg16AfNames = ["BC", "DE", "HL", "AF"];

    internal static readonly string[] ConditionNames = ["NZ", "Z", "NC", "C", "PO", "PE", "P", "M"];

    internal static readonly string[] AluNames = ["ADD A,", "ADC A,", "SUB", "SBC A,", "AND", "XOR", "OR", "CP"];
    internal static readonly string[] RotNames = ["RLC", "RRC", "RL", "RR", "SLA", "SRA", "SLL", "SRL"];

    internal static readonly string[,] EdBlockNames =
    {
        { "LDI", "CPI", "INI", "OUTI" },
        { "LDD", "CPD", "IND", "OUTD" },
        { "LDIR", "CPIR", "INIR", "OTIR" },
        { "LDDR", "CPDR", "INDR", "OTDR" },
    };
}

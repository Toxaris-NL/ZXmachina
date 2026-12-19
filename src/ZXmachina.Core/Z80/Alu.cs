using System.Numerics;
using System.Runtime.CompilerServices;

namespace ZXmachina.Core.Z80;

/// <summary>
/// Pure byte- and word-level Z80 ALU operations and flag lookup tables.
/// </summary>
public static class Alu
{
    private static readonly byte[] s_szxyTable = BuildSzxyTable();
    private static readonly byte[] s_szxypTable = BuildSzxypTable();

    /// <summary>Returns S, Z, X, and Y flags for an 8-bit value.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Szxy(byte value) => s_szxyTable[value];

    /// <summary>Returns S, Z, X, Y, and even-parity PV flags for an 8-bit value.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Szxyp(byte value) => s_szxypTable[value];

    /// <summary>Executes 8-bit ALU operation <paramref name="op"/> (0..7: ADD..CP) on <paramref name="a"/> and <paramref name="b"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Execute(int op, byte a, byte b, byte fIn, out byte fOut)
    {
        switch (op)
        {
            case 0:
                return Add(a, b, false, out fOut);
            case 1:
                return Add(a, b, (fIn & Flags.C) != 0, out fOut);
            case 2:
                return Sub(a, b, false, out fOut);
            case 3:
                return Sub(a, b, (fIn & Flags.C) != 0, out fOut);
            case 4:
                return And(a, b, out fOut);
            case 5:
                return Xor(a, b, out fOut);
            case 6:
                return Or(a, b, out fOut);
            default:
                Cp(a, b, out fOut);
                return a;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Add(byte a, byte b, bool carry, out byte fOut)
    {
        int sum = a + b + (carry ? 1 : 0);
        byte r = (byte)sum;
        byte h = (byte)((a ^ b ^ r) & Flags.H);
        byte pv = (((a ^ ~b) & (a ^ r)) & 0x80) != 0 ? Flags.PV : (byte)0;
        byte c = sum > 0xFF ? Flags.C : (byte)0;
        fOut = (byte)(s_szxyTable[r] | h | pv | c);
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Sub(byte a, byte b, bool carry, out byte fOut)
    {
        int diff = a - b - (carry ? 1 : 0);
        byte r = (byte)diff;
        byte h = (byte)((a ^ b ^ r) & Flags.H);
        byte pv = (((a ^ b) & (a ^ r)) & 0x80) != 0 ? Flags.PV : (byte)0;
        byte c = diff < 0 ? Flags.C : (byte)0;
        fOut = (byte)(s_szxyTable[r] | Flags.N | h | pv | c);
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Cp(byte a, byte b, out byte fOut)
    {
        Sub(a, b, false, out byte subF);
        fOut = (byte)((subF & ~(Flags.X | Flags.Y)) | (b & (Flags.X | Flags.Y)));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte And(byte a, byte b, out byte fOut)
    {
        byte r = (byte)(a & b);
        fOut = (byte)(s_szxypTable[r] | Flags.H);
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Xor(byte a, byte b, out byte fOut)
    {
        byte r = (byte)(a ^ b);
        fOut = s_szxypTable[r];
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Or(byte a, byte b, out byte fOut)
    {
        byte r = (byte)(a | b);
        fOut = s_szxypTable[r];
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Inc(byte value, byte fIn, out byte fOut)
    {
        byte r = (byte)(value + 1);
        byte h = (value & 0x0F) == 0x0F ? Flags.H : (byte)0;
        byte pv = value == 0x7F ? Flags.PV : (byte)0;
        fOut = (byte)(s_szxyTable[r] | h | pv | (fIn & Flags.C));
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Dec(byte value, byte fIn, out byte fOut)
    {
        byte r = (byte)(value - 1);
        byte h = (value & 0x0F) == 0x00 ? Flags.H : (byte)0;
        byte pv = value == 0x80 ? Flags.PV : (byte)0;
        fOut = (byte)(s_szxyTable[r] | Flags.N | h | pv | (fIn & Flags.C));
        return r;
    }

    public static byte Daa(byte a, byte fIn, out byte fOut)
    {
        byte correction = 0;
        bool c = (fIn & Flags.C) != 0;
        bool h = (fIn & Flags.H) != 0;
        bool n = (fIn & Flags.N) != 0;

        if (h || (a & 0x0F) > 9)
        {
            correction |= 0x06;
        }

        if (c || a > 0x99)
        {
            correction |= 0x60;
            c = true;
        }

        byte r = n ? (byte)(a - correction) : (byte)(a + correction);
        byte hOut = (byte)((a ^ r) & Flags.H);
        fOut = (byte)(s_szxypTable[r] | (fIn & Flags.N) | hOut | (c ? Flags.C : 0));
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte Rotate(int op, byte value, byte fIn, out byte fOut)
    {
        byte c;
        byte r;
        switch (op)
        {
            case 0: // RLC
                c = (byte)(value >> 7);
                r = (byte)((value << 1) | c);
                break;
            case 1: // RRC
                c = (byte)(value & 1);
                r = (byte)((value >> 1) | (c << 7));
                break;
            case 2: // RL
                c = (byte)(value >> 7);
                r = (byte)((value << 1) | (fIn & Flags.C));
                break;
            case 3: // RR
                c = (byte)(value & 1);
                r = (byte)((value >> 1) | ((fIn & Flags.C) << 7));
                break;
            case 4: // SLA
                c = (byte)(value >> 7);
                r = (byte)(value << 1);
                break;
            case 5: // SRA
                c = (byte)(value & 1);
                r = (byte)((value >> 1) | (value & 0x80));
                break;
            case 6: // SLL (undocumented)
                c = (byte)(value >> 7);
                r = (byte)((value << 1) | 1);
                break;
            default: // SRL
                c = (byte)(value & 1);
                r = (byte)(value >> 1);
                break;
        }

        fOut = (byte)(s_szxypTable[r] | c);
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Add16(ushort a, ushort b, byte fIn, out byte fOut)
    {
        int sum = a + b;
        ushort r = (ushort)sum;
        byte h = (byte)(((a ^ b ^ r) >> 8) & Flags.H);
        byte xy = (byte)((r >> 8) & (Flags.X | Flags.Y));
        byte c = sum > 0xFFFF ? Flags.C : (byte)0;
        fOut = (byte)((fIn & (Flags.S | Flags.Z | Flags.PV)) | xy | h | c);
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Adc16(ushort a, ushort b, byte fIn, out byte fOut)
    {
        int sum = a + b + (fIn & Flags.C);
        ushort r = (ushort)sum;
        byte s = (byte)((r >> 8) & Flags.S);
        byte z = r == 0 ? Flags.Z : (byte)0;
        byte xy = (byte)((r >> 8) & (Flags.X | Flags.Y));
        byte h = (byte)(((a ^ b ^ r) >> 8) & Flags.H);
        byte pv = (((a ^ ~b) & (a ^ r)) & 0x8000) != 0 ? Flags.PV : (byte)0;
        byte c = sum > 0xFFFF ? Flags.C : (byte)0;
        fOut = (byte)(s | z | xy | h | pv | c);
        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Sbc16(ushort a, ushort b, byte fIn, out byte fOut)
    {
        int diff = a - b - (fIn & Flags.C);
        ushort r = (ushort)diff;
        byte s = (byte)((r >> 8) & Flags.S);
        byte z = r == 0 ? Flags.Z : (byte)0;
        byte xy = (byte)((r >> 8) & (Flags.X | Flags.Y));
        byte h = (byte)(((a ^ b ^ r) >> 8) & Flags.H);
        byte pv = (((a ^ b) & (a ^ r)) & 0x8000) != 0 ? Flags.PV : (byte)0;
        byte c = diff < 0 ? Flags.C : (byte)0;
        fOut = (byte)(s | z | xy | h | pv | Flags.N | c);
        return r;
    }

    private static byte[] BuildSzxyTable()
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            byte f = (byte)(i & (Flags.S | Flags.X | Flags.Y));
            if (i == 0)
            {
                f |= Flags.Z;
            }

            table[i] = f;
        }

        return table;
    }

    private static byte[] BuildSzxypTable()
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            byte f = s_szxyTable[i];
            if ((BitOperations.PopCount((uint)i) & 1) == 0)
            {
                f |= Flags.PV;
            }

            table[i] = f;
        }

        return table;
    }
}

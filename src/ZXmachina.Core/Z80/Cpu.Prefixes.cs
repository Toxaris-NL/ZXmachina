using System.Runtime.CompilerServices;

namespace ZXmachina.Core.Z80;

public sealed partial class Cpu<TBus> where TBus : struct, IBus
{
    partial void ExecuteCbPrefix()
    {
        byte op = FetchM1(Regs.PC++);
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);

        byte v = ReadReg8(z);
        switch (x)
        {
            case 0:
                {
                    byte r = Alu.Rotate(y, v, F, out byte fOut);
                    if (z == 6)
                    {
                        InternalTick(Regs.HL, 1);
                    }

                    WriteReg8(z, r);
                    SetF(fOut);
                    break;
                }
            case 1:
                {
                    if (z == 6)
                    {
                        InternalTick(Regs.HL, 1);
                    }

                    byte xySource = z == 6 ? (byte)(Regs.WZ >> 8) : v;
                    SetBitFlags(y, v, xySource);
                    break;
                }
            case 2:
                if (z == 6)
                {
                    InternalTick(Regs.HL, 1);
                }

                WriteReg8(z, (byte)(v & ~(1 << y)));
                break;
            default:
                if (z == 6)
                {
                    InternalTick(Regs.HL, 1);
                }

                WriteReg8(z, (byte)(v | (1 << y)));
                break;
        }
    }

    partial void ExecuteEdPrefix()
    {
        byte op = FetchM1(Regs.PC++);
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);
        int p = Decode.P(op);
        int q = Decode.Q(op);

        if (x == 1)
        {
            switch (z)
            {
                case 0: // IN r[y],(C) / IN F,(C)
                    {
                        Regs.WZ = (ushort)(Regs.BC + 1);
                        byte v = InPort(Regs.BC);
                        if (y != 6)
                        {
                            WriteReg8(y, v);
                        }

                        SetF((byte)(Alu.Szxyp(v) | (F & Flags.C)));
                        break;
                    }
                case 1: // OUT (C),r[y] / OUT (C),0
                    {
                        byte v = y == 6 ? (byte)0 : ReadReg8(y);
                        OutPort(Regs.BC, v);
                        Regs.WZ = (ushort)(Regs.BC + 1);
                        break;
                    }
                case 2: // SBC/ADC HL,rp[p]
                    {
                        InternalTick(IR, 7);
                        Regs.WZ = (ushort)(Regs.HL + 1);
                        ushort rp = GetReg16Sp(p);
                        Regs.HL = q == 0
                            ? Alu.Sbc16(Regs.HL, rp, F, out byte fOut)
                            : Alu.Adc16(Regs.HL, rp, F, out fOut);
                        SetF(fOut);
                        break;
                    }
                case 3: // LD (nn),rp / LD rp,(nn)
                    {
                        ushort addr = ReadImm16();
                        Regs.WZ = (ushort)(addr + 1);
                        if (q == 0)
                        {
                            WriteMem16(addr, GetReg16Sp(p));
                        }
                        else
                        {
                            SetReg16Sp(p, ReadMem16(addr));
                        }

                        break;
                    }
                case 4: // NEG
                    A = Alu.Sub(0, A, false, out byte negF);
                    SetF(negF);
                    break;
                case 5: // RETN / RETI
                    Regs.PC = Pop16();
                    Regs.WZ = Regs.PC;
                    Regs.Iff1 = Regs.Iff2;
                    break;
                case 6: // IM
                    Regs.IM = Decode.ImModes[y];
                    break;
                default:
                    ExecuteEdX1Z7(y);
                    break;
            }
        }
        else if (x == 2 && y >= 4 && z <= 3)
        {
            ExecuteEdBlock(y, z);
        }
    }

    private void ExecuteEdX1Z7(int y)
    {
        switch (y)
        {
            case 0: // LD I,A
                InternalTick(IR, 1);
                Regs.I = A;
                break;
            case 1: // LD R,A
                InternalTick(IR, 1);
                Regs.R = A;
                break;
            case 2: // LD A,I
                InternalTick(IR, 1);
                A = Regs.I;
                SetF((byte)(Alu.Szxy(A) | (Regs.Iff2 ? Flags.PV : 0) | (F & Flags.C)));
                break;
            case 3: // LD A,R
                InternalTick(IR, 1);
                A = Regs.R;
                SetF((byte)(Alu.Szxy(A) | (Regs.Iff2 ? Flags.PV : 0) | (F & Flags.C)));
                break;
            case 4: // RRD
                {
                    byte m = ReadMem(Regs.HL);
                    InternalTick(Regs.HL, 4);
                    byte newM = (byte)((m >> 4) | (A << 4));
                    A = (byte)((A & 0xF0) | (m & 0x0F));
                    WriteMem(Regs.HL, newM);
                    Regs.WZ = (ushort)(Regs.HL + 1);
                    SetF((byte)(Alu.Szxyp(A) | (F & Flags.C)));
                    break;
                }
            case 5: // RLD
                {
                    byte m = ReadMem(Regs.HL);
                    InternalTick(Regs.HL, 4);
                    byte newM = (byte)((m << 4) | (A & 0x0F));
                    A = (byte)((A & 0xF0) | (m >> 4));
                    WriteMem(Regs.HL, newM);
                    Regs.WZ = (ushort)(Regs.HL + 1);
                    SetF((byte)(Alu.Szxyp(A) | (F & Flags.C)));
                    break;
                }
        }
    }

    private void ExecuteEdBlock(int y, int z)
    {
        int step = (y & 1) == 0 ? 1 : -1;
        bool repeat = y >= 6;

        switch (z)
        {
            case 0: // LDI / LDD / LDIR / LDDR
                {
                    byte val = ReadMem(Regs.HL);
                    WriteMem(Regs.DE, val);
                    InternalTick(Regs.DE, 2);
                    Regs.HL = (ushort)(Regs.HL + step);
                    Regs.DE = (ushort)(Regs.DE + step);
                    Regs.BC--;

                    byte n = (byte)(val + A);
                    byte f = (byte)((F & (Flags.S | Flags.Z | Flags.C))
                        | (Regs.BC != 0 ? Flags.PV : 0)
                        | (n & Flags.X)
                        | ((n & 0x02) != 0 ? Flags.Y : 0));

                    if (repeat && Regs.BC != 0)
                    {
                        InternalTick(Regs.DE, 5);
                        Regs.PC -= 2;
                        Regs.WZ = (ushort)(Regs.PC + 1);
                        f = (byte)((f & ~(Flags.X | Flags.Y)) | ((byte)(Regs.PC >> 8) & (Flags.X | Flags.Y)));
                    }

                    SetF(f);
                    break;
                }
            case 1: // CPI / CPD / CPIR / CPDR
                {
                    byte val = ReadMem(Regs.HL);
                    InternalTick(Regs.HL, 5);
                    Regs.HL = (ushort)(Regs.HL + step);
                    Regs.BC--;

                    Alu.Sub(A, val, false, out byte subF);
                    byte n = (byte)(A - val - ((subF & Flags.H) != 0 ? 1 : 0));
                    byte f = (byte)((subF & (Flags.S | Flags.Z | Flags.H))
                        | Flags.N
                        | (F & Flags.C)
                        | (Regs.BC != 0 ? Flags.PV : 0)
                        | (n & Flags.X)
                        | ((n & 0x02) != 0 ? Flags.Y : 0));

                    if (repeat && Regs.BC != 0 && (f & Flags.Z) == 0)
                    {
                        InternalTick(Regs.HL, 5);
                        Regs.PC -= 2;
                        Regs.WZ = (ushort)(Regs.PC + 1);
                        f = (byte)((f & ~(Flags.X | Flags.Y)) | ((byte)(Regs.PC >> 8) & (Flags.X | Flags.Y)));
                    }
                    else
                    {
                        Regs.WZ = (ushort)(Regs.WZ + step);
                    }

                    SetF(f);
                    break;
                }
            case 2: // INI / IND / INIR / INDR
                {
                    InternalTick(IR, 1);
                    byte val = InPort(Regs.BC);
                    WriteMem(Regs.HL, val);
                    Regs.WZ = (ushort)(Regs.BC + step);
                    byte b = (byte)(B - 1);
                    B = b;
                    Regs.HL = (ushort)(Regs.HL + step);

                    int k = val + ((C + step) & 0xFF);
                    byte cFlag = k > 0xFF ? (byte)(Flags.C | Flags.H) : (byte)0;
                    byte pv = (Alu.Szxyp((byte)((k & 7) ^ b)) & Flags.PV) != 0 ? Flags.PV : (byte)0;
                    byte nFlag = (val & 0x80) != 0 ? Flags.N : (byte)0;
                    byte f = (byte)(Alu.Szxy(b) | nFlag | cFlag | pv);

                    if (repeat && b != 0)
                    {
                        InternalTick(Regs.HL, 5);
                        Regs.PC -= 2;
                        Regs.WZ = (ushort)(Regs.PC + 1);
                        f = AdjustBlockIoRepeatFlags(f, b, val);
                    }

                    SetF(f);
                    break;
                }
            default: // OUTI / OUTD / OTIR / OTDR
                {
                    InternalTick(IR, 1);
                    byte val = ReadMem(Regs.HL);
                    byte b = (byte)(B - 1);
                    B = b;
                    OutPort(Regs.BC, val);
                    Regs.WZ = (ushort)(Regs.BC + step);
                    Regs.HL = (ushort)(Regs.HL + step);

                    int k = val + L;
                    byte cFlag = k > 0xFF ? (byte)(Flags.C | Flags.H) : (byte)0;
                    byte pv = (Alu.Szxyp((byte)((k & 7) ^ b)) & Flags.PV) != 0 ? Flags.PV : (byte)0;
                    byte nFlag = (val & 0x80) != 0 ? Flags.N : (byte)0;
                    byte f = (byte)(Alu.Szxy(b) | nFlag | cFlag | pv);

                    if (repeat && b != 0)
                    {
                        InternalTick(Regs.HL, 5);
                        Regs.PC -= 2;
                        Regs.WZ = (ushort)(Regs.PC + 1);
                        f = AdjustBlockIoRepeatFlags(f, b, val);
                    }

                    SetF(f);
                    break;
                }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte AdjustBlockIoRepeatFlags(byte f, byte b, byte val)
    {
        f = (byte)((f & ~(Flags.X | Flags.Y | Flags.H)) | ((byte)(Regs.PC >> 8) & (Flags.X | Flags.Y)));
        if ((f & Flags.C) != 0)
        {
            bool neg = (val & 0x80) != 0;
            if ((neg && (b & 0x0F) == 0) || (!neg && (b & 0x0F) == 0x0F))
            {
                f |= Flags.H;
            }

            byte bAdj = neg ? (byte)(b - 1) : (byte)(b + 1);
            if ((Alu.Szxyp((byte)(bAdj & 7)) & Flags.PV) == 0)
            {
                f ^= Flags.PV;
            }
        }
        else if ((Alu.Szxyp((byte)(b & 7)) & Flags.PV) == 0)
        {
            f ^= Flags.PV;
        }

        return f;
    }

    partial void ExecuteIndexPrefix(bool isIy)
    {
        Regs.Q = 0;
        byte op;
        while (true)
        {
            op = FetchM1(Regs.PC++);
            if (op == 0xDD)
            {
                isIy = false;
                Regs.Q = 0;
                continue;
            }

            if (op == 0xFD)
            {
                isIy = true;
                Regs.Q = 0;
                continue;
            }

            break;
        }

        if (op == 0xCB)
        {
            ExecuteIndexedCbPrefix(isIy);
            return;
        }

        if (op == 0xED)
        {
            ExecuteEdPrefix();
            return;
        }

        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);
        int p = Decode.P(op);
        int q = Decode.Q(op);

        switch (x)
        {
            case 0:
                if (z == 1 && q == 1)
                {
                    InternalTick(IR, 7);
                    ushort idx = GetIndex(isIy);
                    Regs.WZ = (ushort)(idx + 1);
                    ushort rp = p == 2 ? idx : GetReg16Sp(p);
                    SetIndex(isIy, Alu.Add16(idx, rp, F, out byte fOut));
                    SetF(fOut);
                    return;
                }

                if ((z == 1 && p == 2) || (z == 2 && p == 2) || (z == 3 && p == 2))
                {
                    ExecuteIndexX0Pair(isIy, z, q);
                    return;
                }

                if (z == 4 && y is 4 or 5 or 6)
                {
                    if (y == 6)
                    {
                        ushort addr = ReadIndexedAddress(isIy);
                        byte v = ReadMem(addr);
                        byte r = Alu.Inc(v, F, out byte fOut);
                        InternalTick(addr, 1);
                        WriteMem(addr, r);
                        SetF(fOut);
                    }
                    else
                    {
                        byte v = ReadIndexHalf(isIy, y == 4);
                        byte r = Alu.Inc(v, F, out byte fOut);
                        WriteIndexHalf(isIy, y == 4, r);
                        SetF(fOut);
                    }

                    return;
                }

                if (z == 5 && y is 4 or 5 or 6)
                {
                    if (y == 6)
                    {
                        ushort addr = ReadIndexedAddress(isIy);
                        byte v = ReadMem(addr);
                        byte r = Alu.Dec(v, F, out byte fOut);
                        InternalTick(addr, 1);
                        WriteMem(addr, r);
                        SetF(fOut);
                    }
                    else
                    {
                        byte v = ReadIndexHalf(isIy, y == 4);
                        byte r = Alu.Dec(v, F, out byte fOut);
                        WriteIndexHalf(isIy, y == 4, r);
                        SetF(fOut);
                    }

                    return;
                }

                if (z == 6 && y is 4 or 5 or 6)
                {
                    if (y == 6)
                    {
                        sbyte disp = (sbyte)ReadImm8();
                        ushort addr = (ushort)(GetIndex(isIy) + disp);
                        Regs.WZ = addr;
                        byte n = ReadImm8();
                        InternalTick((ushort)(Regs.PC - 1), 2);
                        WriteMem(addr, n);
                    }
                    else
                    {
                        WriteIndexHalf(isIy, y == 4, ReadImm8());
                    }

                    return;
                }

                ExecuteUnprefixed(op);
                break;

            case 1:
                if (y == 6 && z == 6)
                {
                    Regs.Halted = true;
                    return;
                }

                if (y == 6 || z == 6)
                {
                    ushort addr = ReadIndexedAddress(isIy);
                    if (y == 6)
                    {
                        WriteMem(addr, ReadReg8(z));
                    }
                    else
                    {
                        WriteReg8(y, ReadMem(addr));
                    }

                    return;
                }

                if (y is 4 or 5 || z is 4 or 5)
                {
                    byte v = z is 4 or 5 ? ReadIndexHalf(isIy, z == 4) : ReadReg8(z);
                    if (y is 4 or 5)
                    {
                        WriteIndexHalf(isIy, y == 4, v);
                    }
                    else
                    {
                        WriteReg8(y, v);
                    }

                    return;
                }

                ExecuteUnprefixed(op);
                break;

            case 2:
                if (z == 6)
                {
                    ushort addr = ReadIndexedAddress(isIy);
                    byte v = ReadMem(addr);
                    A = Alu.Execute(y, A, v, F, out byte fOut);
                    SetF(fOut);
                    return;
                }

                if (z is 4 or 5)
                {
                    byte v = ReadIndexHalf(isIy, z == 4);
                    A = Alu.Execute(y, A, v, F, out byte fOut);
                    SetF(fOut);
                    return;
                }

                ExecuteUnprefixed(op);
                break;

            default:
                if (z == 1 && (q == 0 && p == 2 || q == 1 && p is 2 or 3))
                {
                    if (q == 0)
                    {
                        SetIndex(isIy, Pop16());
                    }
                    else if (p == 2)
                    {
                        Regs.PC = GetIndex(isIy);
                    }
                    else
                    {
                        InternalTick(IR, 2);
                        Regs.SP = GetIndex(isIy);
                    }

                    return;
                }

                if (z == 3 && y == 4)
                {
                    ushort lo = ReadMem(Regs.SP);
                    ushort hi = ReadMem((ushort)(Regs.SP + 1));
                    InternalTick((ushort)(Regs.SP + 1), 1);
                    ushort val = (ushort)(lo | (hi << 8));
                    ushort idx = GetIndex(isIy);
                    WriteMem((ushort)(Regs.SP + 1), (byte)(idx >> 8));
                    WriteMem(Regs.SP, (byte)idx);
                    InternalTick(Regs.SP, 2);
                    SetIndex(isIy, val);
                    Regs.WZ = val;
                    return;
                }

                if (z == 5 && q == 0 && p == 2)
                {
                    InternalTick(IR, 1);
                    Push16(GetIndex(isIy));
                    return;
                }

                ExecuteUnprefixed(op);
                break;
        }
    }

    private void ExecuteIndexX0Pair(bool isIy, int z, int q)
    {
        switch (z)
        {
            case 1:
                SetIndex(isIy, ReadImm16());
                break;
            case 2:
                {
                    ushort addr = ReadImm16();
                    Regs.WZ = (ushort)(addr + 1);
                    if (q == 0)
                    {
                        WriteMem16(addr, GetIndex(isIy));
                    }
                    else
                    {
                        SetIndex(isIy, ReadMem16(addr));
                    }

                    break;
                }
            default:
                InternalTick(IR, 2);
                SetIndex(isIy, (ushort)(GetIndex(isIy) + (q == 0 ? 1 : -1)));
                break;
        }
    }

    private void ExecuteIndexedCbPrefix(bool isIy)
    {
        sbyte disp = (sbyte)ReadImm8();
        ushort addr = (ushort)(GetIndex(isIy) + disp);
        Regs.WZ = addr;

        byte op = ReadImm8();
        InternalTick((ushort)(Regs.PC - 1), 2);

        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);

        byte v = ReadMem(addr);
        switch (x)
        {
            case 0:
                {
                    byte r = Alu.Rotate(y, v, F, out byte fOut);
                    InternalTick(addr, 1);
                    WriteMem(addr, r);
                    if (z != 6)
                    {
                        WriteReg8(z, r);
                    }

                    SetF(fOut);
                    break;
                }
            case 1:
                InternalTick(addr, 1);
                SetBitFlags(y, v, (byte)(addr >> 8));
                break;
            case 2:
                {
                    byte r = (byte)(v & ~(1 << y));
                    InternalTick(addr, 1);
                    WriteMem(addr, r);
                    if (z != 6)
                    {
                        WriteReg8(z, r);
                    }

                    break;
                }
            default:
                {
                    byte r = (byte)(v | (1 << y));
                    InternalTick(addr, 1);
                    WriteMem(addr, r);
                    if (z != 6)
                    {
                        WriteReg8(z, r);
                    }

                    break;
                }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetBitFlags(int bit, byte value, byte xySource)
    {
        bool bitSet = (value & (1 << bit)) != 0;
        byte f = (byte)((F & Flags.C)
            | Flags.H
            | (bitSet ? 0 : Flags.Z | Flags.PV)
            | (bitSet && bit == 7 ? Flags.S : 0)
            | (xySource & (Flags.X | Flags.Y)));
        SetF(f);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort ReadIndexedAddress(bool isIy)
    {
        sbyte disp = (sbyte)ReadImm8();
        InternalTick((ushort)(Regs.PC - 1), 5);
        ushort addr = (ushort)(GetIndex(isIy) + disp);
        Regs.WZ = addr;
        return addr;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort GetIndex(bool isIy) => isIy ? Regs.IY : Regs.IX;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetIndex(bool isIy, ushort value)
    {
        if (isIy)
        {
            Regs.IY = value;
        }
        else
        {
            Regs.IX = value;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadIndexHalf(bool isIy, bool high)
    {
        ushort v = isIy ? Regs.IY : Regs.IX;
        return high ? (byte)(v >> 8) : (byte)v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteIndexHalf(bool isIy, bool high, byte value)
    {
        ushort v = isIy ? Regs.IY : Regs.IX;
        v = high
            ? (ushort)((v & 0x00FF) | (value << 8))
            : (ushort)((v & 0xFF00) | value);
        if (isIy)
        {
            Regs.IY = v;
        }
        else
        {
            Regs.IX = v;
        }
    }
}

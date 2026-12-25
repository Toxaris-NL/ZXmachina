using System.Runtime.CompilerServices;

namespace ZXmachina.Core.Z80;

/// <summary>
/// Z80 CPU core parameterized over <typeparamref name="TBus"/> for JIT devirtualisation.
/// All memory, port, and timing accesses go exclusively through <see cref="IBus"/>.
/// </summary>
public sealed partial class Cpu<TBus> where TBus : struct, IBus
{
    private TBus _bus;
    private bool _intLine;
    private bool _nmiPending;
    private bool _eiSetThisStep;
    private bool _qModified;

    /// <summary>Complete architectural and hidden register state.</summary>
    public Regs Regs;

    /// <summary>Direct reference to the underlying bus struct.</summary>
    public ref TBus Bus => ref _bus;

    public Cpu(TBus bus)
    {
        _bus = bus;
        Reset();
    }

    /// <summary>Resets architectural registers and interrupt state to power-on defaults.</summary>
    public void Reset()
    {
        Regs = new Regs
        {
            AF = 0xFFFF,
            SP = 0xFFFF,
        };
        _intLine = false;
        _nmiPending = false;
    }

    /// <summary>Sets the maskable interrupt (INT) line level.</summary>
    public void SetInterrupt(bool active) => _intLine = active;

    /// <summary>Latches a non-maskable interrupt (NMI) edge.</summary>
    public void TriggerNmi() => _nmiPending = true;

    /// <summary>Executes one instruction (or one HALT NOP cycle / interrupt acknowledge sequence).</summary>
    public void Step()
    {
        _eiSetThisStep = false;
        _qModified = false;

        if (_nmiPending)
        {
            _nmiPending = false;
            AcceptNmi();
            return;
        }

        if (_intLine && Regs.Iff1 && !Regs.EiPending)
        {
            AcceptInterrupt();
            return;
        }

        Regs.EiPending = false;

        if (Regs.Halted)
        {
            // HALT executes NOP-like M1 cycles at PC without advancing PC.
            _ = FetchM1(Regs.PC);
            Regs.Q = 0;
            return;
        }

        byte op = FetchM1(Regs.PC++);
        ExecuteUnprefixed(op);

        if (!_qModified)
        {
            Regs.Q = 0;
        }

        if (_eiSetThisStep)
        {
            Regs.EiPending = true;
        }
    }

    private void ExecuteUnprefixed(byte op)
    {
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);

        switch (x)
        {
            case 0:
                ExecuteX0(y, z, Decode.P(op), Decode.Q(op));
                break;
            case 1:
                if (y == 6 && z == 6)
                {
                    Regs.Halted = true;
                }
                else
                {
                    byte v = ReadReg8(z);
                    WriteReg8(y, v);
                }

                break;
            case 2:
                {
                    byte v = ReadReg8(z);
                    byte f = F;
                    A = Alu.Execute(y, A, v, f, out byte fOut);
                    SetF(fOut);
                    break;
                }
            default:
                ExecuteX3(y, z, Decode.P(op), Decode.Q(op));
                break;
        }
    }

    private void ExecuteX0(int y, int z, int p, int q)
    {
        switch (z)
        {
            case 0:
                switch (y)
                {
                    case 0: // NOP
                        break;
                    case 1: // EX AF,AF'
                        (Regs.AF, Regs.AF2) = (Regs.AF2, Regs.AF);
                        break;
                    case 2: // DJNZ e
                        {
                            InternalTick(IR, 1);
                            sbyte disp = (sbyte)ReadImm8();
                            byte b = (byte)(B - 1);
                            B = b;
                            if (b != 0)
                            {
                                InternalTick((ushort)(Regs.PC - 1), 5);
                                Regs.PC = (ushort)(Regs.PC + disp);
                                Regs.WZ = Regs.PC;
                            }

                            break;
                        }
                    case 3: // JR e
                        {
                            sbyte disp = (sbyte)ReadImm8();
                            InternalTick((ushort)(Regs.PC - 1), 5);
                            Regs.PC = (ushort)(Regs.PC + disp);
                            Regs.WZ = Regs.PC;
                            break;
                        }
                    default: // JR cc,e
                        {
                            sbyte disp = (sbyte)ReadImm8();
                            if (EvalCondition(y - 4))
                            {
                                InternalTick((ushort)(Regs.PC - 1), 5);
                                Regs.PC = (ushort)(Regs.PC + disp);
                                Regs.WZ = Regs.PC;
                            }

                            break;
                        }
                }

                break;

            case 1:
                if (q == 0)
                {
                    SetReg16Sp(p, ReadImm16());
                }
                else
                {
                    InternalTick(IR, 7);
                    ushort hl = Regs.HL;
                    Regs.WZ = (ushort)(hl + 1);
                    Regs.HL = Alu.Add16(hl, GetReg16Sp(p), F, out byte fOut);
                    SetF(fOut);
                }

                break;

            case 2:
                switch (p)
                {
                    case 0:
                        if (q == 0)
                        {
                            WriteMem(Regs.BC, A);
                            Regs.WZ = (ushort)(((Regs.BC + 1) & 0xFF) | (A << 8));
                        }
                        else
                        {
                            A = ReadMem(Regs.BC);
                            Regs.WZ = (ushort)(Regs.BC + 1);
                        }

                        break;
                    case 1:
                        if (q == 0)
                        {
                            WriteMem(Regs.DE, A);
                            Regs.WZ = (ushort)(((Regs.DE + 1) & 0xFF) | (A << 8));
                        }
                        else
                        {
                            A = ReadMem(Regs.DE);
                            Regs.WZ = (ushort)(Regs.DE + 1);
                        }

                        break;
                    case 2:
                        {
                            ushort addr = ReadImm16();
                            Regs.WZ = (ushort)(addr + 1);
                            if (q == 0)
                            {
                                WriteMem16(addr, Regs.HL);
                            }
                            else
                            {
                                Regs.HL = ReadMem16(addr);
                            }

                            break;
                        }
                    default:
                        {
                            ushort addr = ReadImm16();
                            if (q == 0)
                            {
                                WriteMem(addr, A);
                                Regs.WZ = (ushort)(((addr + 1) & 0xFF) | (A << 8));
                            }
                            else
                            {
                                A = ReadMem(addr);
                                Regs.WZ = (ushort)(addr + 1);
                            }

                            break;
                        }
                }

                break;

            case 3:
                InternalTick(IR, 2);
                if (q == 0)
                {
                    SetReg16Sp(p, (ushort)(GetReg16Sp(p) + 1));
                }
                else
                {
                    SetReg16Sp(p, (ushort)(GetReg16Sp(p) - 1));
                }

                break;

            case 4:
                {
                    byte v = ReadReg8(y);
                    byte r = Alu.Inc(v, F, out byte fOut);
                    if (y == 6)
                    {
                        InternalTick(Regs.HL, 1);
                    }

                    WriteReg8(y, r);
                    SetF(fOut);
                    break;
                }

            case 5:
                {
                    byte v = ReadReg8(y);
                    byte r = Alu.Dec(v, F, out byte fOut);
                    if (y == 6)
                    {
                        InternalTick(Regs.HL, 1);
                    }

                    WriteReg8(y, r);
                    SetF(fOut);
                    break;
                }

            case 6:
                WriteReg8(y, ReadImm8());
                break;

            default:
                ExecuteAccumulatorFlagOp(y);
                break;
        }
    }

    private void ExecuteAccumulatorFlagOp(int y)
    {
        byte f = F;
        switch (y)
        {
            case 0: // RLCA
                {
                    byte c = (byte)(A >> 7);
                    A = (byte)((A << 1) | c);
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV)) | (A & (Flags.X | Flags.Y)) | c));
                    break;
                }
            case 1: // RRCA
                {
                    byte c = (byte)(A & 1);
                    A = (byte)((A >> 1) | (c << 7));
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV)) | (A & (Flags.X | Flags.Y)) | c));
                    break;
                }
            case 2: // RLA
                {
                    byte c = (byte)(A >> 7);
                    A = (byte)((A << 1) | (f & Flags.C));
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV)) | (A & (Flags.X | Flags.Y)) | c));
                    break;
                }
            case 3: // RRA
                {
                    byte c = (byte)(A & 1);
                    A = (byte)((A >> 1) | ((f & Flags.C) << 7));
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV)) | (A & (Flags.X | Flags.Y)) | c));
                    break;
                }
            case 4: // DAA
                {
                    A = Alu.Daa(A, f, out byte fOut);
                    SetF(fOut);
                    break;
                }
            case 5: // CPL
                {
                    A = (byte)~A;
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV | Flags.C)) | Flags.H | Flags.N | (A & (Flags.X | Flags.Y))));
                    break;
                }
            case 6: // SCF
                {
                    byte xy = (byte)(((f ^ Regs.Q) & (Flags.X | Flags.Y)) | (A & (Flags.X | Flags.Y)));
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV)) | xy | Flags.C));
                    break;
                }
            default: // CCF
                {
                    byte xy = (byte)(((f ^ Regs.Q) & (Flags.X | Flags.Y)) | (A & (Flags.X | Flags.Y)));
                    byte hc = (f & Flags.C) != 0 ? Flags.H : Flags.C;
                    SetF((byte)((f & (Flags.S | Flags.Z | Flags.PV)) | xy | hc));
                    break;
                }
        }
    }

    private void ExecuteX3(int y, int z, int p, int q)
    {
        switch (z)
        {
            case 0: // RET cc
                InternalTick(IR, 1);
                if (EvalCondition(y))
                {
                    Regs.PC = Pop16();
                    Regs.WZ = Regs.PC;
                }

                break;

            case 1:
                if (q == 0)
                {
                    SetReg16Af(p, Pop16());
                }
                else
                {
                    switch (p)
                    {
                        case 0: // RET
                            Regs.PC = Pop16();
                            Regs.WZ = Regs.PC;
                            break;
                        case 1: // EXX
                            (Regs.BC, Regs.BC2) = (Regs.BC2, Regs.BC);
                            (Regs.DE, Regs.DE2) = (Regs.DE2, Regs.DE);
                            (Regs.HL, Regs.HL2) = (Regs.HL2, Regs.HL);
                            break;
                        case 2: // JP (HL)
                            Regs.PC = Regs.HL;
                            break;
                        default: // LD SP,HL
                            InternalTick(IR, 2);
                            Regs.SP = Regs.HL;
                            break;
                    }
                }

                break;

            case 2: // JP cc,nn
                {
                    ushort nn = ReadImm16();
                    Regs.WZ = nn;
                    if (EvalCondition(y))
                    {
                        Regs.PC = nn;
                    }

                    break;
                }

            case 3:
                switch (y)
                {
                    case 0: // JP nn
                        {
                            ushort nn = ReadImm16();
                            Regs.WZ = nn;
                            Regs.PC = nn;
                            break;
                        }
                    case 1: // CB prefix
                        ExecuteCbPrefix();
                        break;
                    case 2: // OUT (n),A
                        {
                            byte n = ReadImm8();
                            ushort port = (ushort)((A << 8) | n);
                            OutPort(port, A);
                            Regs.WZ = (ushort)(((n + 1) & 0xFF) | (A << 8));
                            break;
                        }
                    case 3: // IN A,(n)
                        {
                            byte n = ReadImm8();
                            ushort port = (ushort)((A << 8) | n);
                            Regs.WZ = (ushort)(port + 1);
                            A = InPort(port);
                            break;
                        }
                    case 4: // EX (SP),HL
                        {
                            ushort lo = ReadMem(Regs.SP);
                            ushort hi = ReadMem((ushort)(Regs.SP + 1));
                            InternalTick((ushort)(Regs.SP + 1), 1);
                            ushort val = (ushort)(lo | (hi << 8));
                            WriteMem((ushort)(Regs.SP + 1), (byte)(Regs.HL >> 8));
                            WriteMem(Regs.SP, (byte)Regs.HL);
                            InternalTick(Regs.SP, 2);
                            Regs.HL = val;
                            Regs.WZ = val;
                            break;
                        }
                    case 5: // EX DE,HL
                        (Regs.DE, Regs.HL) = (Regs.HL, Regs.DE);
                        break;
                    case 6: // DI
                        Regs.Iff1 = false;
                        Regs.Iff2 = false;
                        break;
                    default: // EI
                        Regs.Iff1 = true;
                        Regs.Iff2 = true;
                        _eiSetThisStep = true;
                        break;
                }

                break;

            case 4: // CALL cc,nn
                {
                    ushort nn = ReadImm16();
                    Regs.WZ = nn;
                    if (EvalCondition(y))
                    {
                        InternalTick((ushort)(Regs.PC - 1), 1);
                        Push16(Regs.PC);
                        Regs.PC = nn;
                    }

                    break;
                }

            case 5:
                if (q == 0)
                {
                    InternalTick(IR, 1);
                    Push16(GetReg16Af(p));
                }
                else
                {
                    switch (p)
                    {
                        case 0: // CALL nn
                            {
                                ushort nn = ReadImm16();
                                Regs.WZ = nn;
                                InternalTick((ushort)(Regs.PC - 1), 1);
                                Push16(Regs.PC);
                                Regs.PC = nn;
                                break;
                            }
                        case 1: // DD prefix
                            ExecuteIndexPrefix(isIy: false);
                            break;
                        case 2: // ED prefix
                            ExecuteEdPrefix();
                            break;
                        default: // FD prefix
                            ExecuteIndexPrefix(isIy: true);
                            break;
                    }
                }

                break;

            case 6: // alu[y] n
                {
                    byte n = ReadImm8();
                    A = Alu.Execute(y, A, n, F, out byte fOut);
                    SetF(fOut);
                    break;
                }

            default: // RST y*8
                InternalTick(IR, 1);
                Push16(Regs.PC);
                Regs.PC = (ushort)(y * 8);
                Regs.WZ = Regs.PC;
                break;
        }
    }

    private void AcceptInterrupt()
    {
        Regs.Halted = false;
        Regs.Iff1 = false;
        Regs.Iff2 = false;
        Regs.Q = 0;

        // Interrupt acknowledge M1 cycle: 6 T-states (with R increment) + Push PC.
        IncrementR();
        _bus.Contend(Regs.PC, 6);
        _bus.Tick(6);

        switch (Regs.IM)
        {
            case 0:
            case 1:
                InternalTick(IR, 1);
                Push16(Regs.PC);
                Regs.PC = 0x0038;
                Regs.WZ = Regs.PC;
                break;
            default:
                InternalTick(IR, 1);
                Push16(Regs.PC);
                ushort vectorAddr = (ushort)((Regs.I << 8) | 0xFF);
                Regs.PC = ReadMem16(vectorAddr);
                Regs.WZ = Regs.PC;
                break;
        }
    }

    private void AcceptNmi()
    {
        Regs.Halted = false;
        Regs.Iff1 = false;
        Regs.Q = 0;

        IncrementR();
        _bus.Contend(Regs.PC, 5);
        _bus.Tick(5);
        Push16(Regs.PC);
        Regs.PC = 0x0066;
        Regs.WZ = Regs.PC;
    }

    // --- Prefix hooks (implemented in Cpu.Prefixes.cs) ---
    partial void ExecuteCbPrefix();
    partial void ExecuteEdPrefix();
    partial void ExecuteIndexPrefix(bool isIy);

    // --- Bus & M-cycle helpers ---

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte FetchM1(ushort address)
    {
        _bus.Contend(address, 4);
        byte value = _bus.Read(address);
        _bus.Tick(4);
        IncrementR();
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadMem(ushort address)
    {
        _bus.Contend(address, 3);
        byte value = _bus.Read(address);
        _bus.Tick(3);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteMem(ushort address, byte value)
    {
        _bus.Contend(address, 3);
        _bus.Write(address, value);
        _bus.Tick(3);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadImm8() => ReadMem(Regs.PC++);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort ReadImm16()
    {
        byte lo = ReadMem(Regs.PC++);
        byte hi = ReadMem(Regs.PC++);
        return (ushort)(lo | (hi << 8));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort ReadMem16(ushort address)
    {
        byte lo = ReadMem(address);
        byte hi = ReadMem((ushort)(address + 1));
        return (ushort)(lo | (hi << 8));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteMem16(ushort address, ushort value)
    {
        WriteMem(address, (byte)value);
        WriteMem((ushort)(address + 1), (byte)(value >> 8));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Push16(ushort value)
    {
        Regs.SP--;
        WriteMem(Regs.SP, (byte)(value >> 8));
        Regs.SP--;
        WriteMem(Regs.SP, (byte)value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort Pop16()
    {
        byte lo = ReadMem(Regs.SP);
        Regs.SP++;
        byte hi = ReadMem(Regs.SP);
        Regs.SP++;
        return (ushort)(lo | (hi << 8));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte InPort(ushort port)
    {
        _bus.Contend(port, 4);
        byte value = _bus.PortIn(port);
        _bus.Tick(4);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void OutPort(ushort port, byte value)
    {
        _bus.Contend(port, 4);
        _bus.PortOut(port, value);
        _bus.Tick(4);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void InternalTick(ushort address, int tStates)
    {
        _bus.Contend(address, tStates);
        _bus.Tick(tStates);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void IncrementR() => Regs.R = (byte)((Regs.R & 0x80) | ((Regs.R + 1) & 0x7F));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetF(byte value)
    {
        F = value;
        Regs.Q = value;
        _qModified = true;
    }

    // --- Register accessors ---

    private ushort IR => (ushort)((Regs.I << 8) | Regs.R);

    private byte A
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)(Regs.AF >> 8);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.AF = (ushort)((Regs.AF & 0x00FF) | (value << 8));
    }

    private byte F
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)Regs.AF;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.AF = (ushort)((Regs.AF & 0xFF00) | value);
    }

    private byte B
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)(Regs.BC >> 8);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.BC = (ushort)((Regs.BC & 0x00FF) | (value << 8));
    }

    private byte C
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)Regs.BC;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.BC = (ushort)((Regs.BC & 0xFF00) | value);
    }

    private byte D
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)(Regs.DE >> 8);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.DE = (ushort)((Regs.DE & 0x00FF) | (value << 8));
    }

    private byte E
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)Regs.DE;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.DE = (ushort)((Regs.DE & 0xFF00) | value);
    }

    private byte H
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)(Regs.HL >> 8);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.HL = (ushort)((Regs.HL & 0x00FF) | (value << 8));
    }

    private byte L
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (byte)Regs.HL;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => Regs.HL = (ushort)((Regs.HL & 0xFF00) | value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadReg8(int index) => index switch
    {
        0 => B,
        1 => C,
        2 => D,
        3 => E,
        4 => H,
        5 => L,
        6 => ReadMem(Regs.HL),
        _ => A,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteReg8(int index, byte value)
    {
        switch (index)
        {
            case 0: B = value; break;
            case 1: C = value; break;
            case 2: D = value; break;
            case 3: E = value; break;
            case 4: H = value; break;
            case 5: L = value; break;
            case 6: WriteMem(Regs.HL, value); break;
            default: A = value; break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort GetReg16Sp(int p) => p switch
    {
        0 => Regs.BC,
        1 => Regs.DE,
        2 => Regs.HL,
        _ => Regs.SP,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetReg16Sp(int p, ushort value)
    {
        switch (p)
        {
            case 0: Regs.BC = value; break;
            case 1: Regs.DE = value; break;
            case 2: Regs.HL = value; break;
            default: Regs.SP = value; break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort GetReg16Af(int p) => p switch
    {
        0 => Regs.BC,
        1 => Regs.DE,
        2 => Regs.HL,
        _ => Regs.AF,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetReg16Af(int p, ushort value)
    {
        switch (p)
        {
            case 0: Regs.BC = value; break;
            case 1: Regs.DE = value; break;
            case 2: Regs.HL = value; break;
            default: Regs.AF = value; break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool EvalCondition(int cc)
    {
        byte f = F;
        return cc switch
        {
            0 => (f & Flags.Z) == 0,   // NZ
            1 => (f & Flags.Z) != 0,   // Z
            2 => (f & Flags.C) == 0,   // NC
            3 => (f & Flags.C) != 0,   // C
            4 => (f & Flags.PV) == 0,  // PO
            5 => (f & Flags.PV) != 0,  // PE
            6 => (f & Flags.S) == 0,   // P
            _ => (f & Flags.S) != 0,   // M
        };
    }
}

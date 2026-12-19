namespace ZXmachina.Core.Z80;

/// <summary>Result of disassembling a single Z80 instruction.</summary>
public readonly record struct DisassembledInstruction(ushort Address, int Length, string Text);

/// <summary>
/// Z80 disassembler sharing bit-field decode tables with <see cref="Cpu{TBus}"/>.
/// Formats output in z88dk/SkoolKit style and never touches <see cref="IBus"/>.
/// </summary>
public static class Disassembler
{
    private enum IndexMode
    {
        None,
        Ix,
        Iy,
    }

    /// <summary>Disassembles the instruction at the start of <paramref name="bytes"/>.</summary>
    public static DisassembledInstruction Disassemble(ReadOnlySpan<byte> bytes, ushort address)
    {
        if (bytes.IsEmpty)
        {
            return new DisassembledInstruction(address, 0, string.Empty);
        }

        int pos = 0;
        var index = IndexMode.None;

        while (pos < bytes.Length && bytes[pos] is 0xDD or 0xFD)
        {
            index = bytes[pos] == 0xDD ? IndexMode.Ix : IndexMode.Iy;
            pos++;
        }

        if (pos >= bytes.Length)
        {
            return new DisassembledInstruction(address, pos, $"DEFB ${bytes[0]:X2}");
        }

        byte op = bytes[pos++];
        if (op == 0xCB)
        {
            return index == IndexMode.None
                ? DisassembleCb(bytes, address, pos)
                : DisassembleIndexedCb(bytes, address, pos, index);
        }

        if (op == 0xED)
        {
            return DisassembleEd(bytes, address, pos);
        }

        return DisassembleMain(bytes, address, pos, op, index);
    }

    private static DisassembledInstruction DisassembleCb(ReadOnlySpan<byte> bytes, ushort address, int pos)
    {
        if (pos >= bytes.Length)
        {
            return new DisassembledInstruction(address, pos, $"DEFB ${bytes[0]:X2}");
        }

        byte op = bytes[pos++];
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);
        string reg = Decode.Reg8Names[z];

        string text = x switch
        {
            0 => $"{Decode.RotNames[y]} {reg}",
            1 => $"BIT {y},{reg}",
            2 => $"RES {y},{reg}",
            _ => $"SET {y},{reg}",
        };

        return new DisassembledInstruction(address, pos, text);
    }

    private static DisassembledInstruction DisassembleIndexedCb(ReadOnlySpan<byte> bytes, ushort address, int pos, IndexMode index)
    {
        if (pos + 1 >= bytes.Length)
        {
            return new DisassembledInstruction(address, bytes.Length, $"DEFB ${bytes[0]:X2}");
        }

        sbyte disp = (sbyte)bytes[pos++];
        byte op = bytes[pos++];
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);
        string mem = FormatIndexMem(index, disp);

        string text = x switch
        {
            0 => z == 6 ? $"{Decode.RotNames[y]} {mem}" : $"{Decode.RotNames[y]} {mem},{Decode.Reg8Names[z]}",
            1 => $"BIT {y},{mem}",
            2 => z == 6 ? $"RES {y},{mem}" : $"RES {y},{mem},{Decode.Reg8Names[z]}",
            _ => z == 6 ? $"SET {y},{mem}" : $"SET {y},{mem},{Decode.Reg8Names[z]}",
        };

        return new DisassembledInstruction(address, pos, text);
    }

    private static DisassembledInstruction DisassembleEd(ReadOnlySpan<byte> bytes, ushort address, int pos)
    {
        if (pos >= bytes.Length)
        {
            return new DisassembledInstruction(address, pos, $"DEFB ${bytes[0]:X2}");
        }

        byte op = bytes[pos++];
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);
        int p = Decode.P(op);
        int q = Decode.Q(op);

        if (x == 1)
        {
            switch (z)
            {
                case 0:
                    return new DisassembledInstruction(address, pos, y == 6 ? "IN F,(C)" : $"IN {Decode.Reg8Names[y]},(C)");
                case 1:
                    return new DisassembledInstruction(address, pos, y == 6 ? "OUT (C),0" : $"OUT (C),{Decode.Reg8Names[y]}");
                case 2:
                    return new DisassembledInstruction(address, pos, $"{(q == 0 ? "SBC" : "ADC")} HL,{Decode.Reg16SpNames[p]}");
                case 3:
                    if (!TryReadWord(bytes, ref pos, out ushort nn))
                    {
                        return Truncated(bytes, address);
                    }

                    string rp = Decode.Reg16SpNames[p];
                    return new DisassembledInstruction(address, pos, q == 0 ? $"LD (${nn:X4}),{rp}" : $"LD {rp},(${nn:X4})");
                case 4:
                    return new DisassembledInstruction(address, pos, "NEG");
                case 5:
                    return new DisassembledInstruction(address, pos, y == 1 ? "RETI" : "RETN");
                case 6:
                    return new DisassembledInstruction(address, pos, $"IM {Decode.ImModes[y]}");
                default:
                    string? misc = y switch
                    {
                        0 => "LD I,A",
                        1 => "LD R,A",
                        2 => "LD A,I",
                        3 => "LD A,R",
                        4 => "RRD",
                        5 => "RLD",
                        _ => null,
                    };
                    if (misc is not null)
                    {
                        return new DisassembledInstruction(address, pos, misc);
                    }

                    break;
            }
        }
        else if (x == 2 && y >= 4 && z <= 3)
        {
            return new DisassembledInstruction(address, pos, Decode.EdBlockNames[y - 4, z]);
        }

        return new DisassembledInstruction(address, pos, $"DEFB ${bytes[0]:X2},${op:X2}");
    }

    private static DisassembledInstruction DisassembleMain(ReadOnlySpan<byte> bytes, ushort address, int pos, byte op, IndexMode index)
    {
        int x = Decode.X(op);
        int y = Decode.Y(op);
        int z = Decode.Z(op);
        int p = Decode.P(op);
        int q = Decode.Q(op);

        string idxName = index == IndexMode.Ix ? "IX" : "IY";

        switch (x)
        {
            case 0:
                switch (z)
                {
                    case 0:
                        switch (y)
                        {
                            case 0: return new DisassembledInstruction(address, pos, "NOP");
                            case 1: return new DisassembledInstruction(address, pos, "EX AF,AF'");
                            case 2:
                                if (!TryReadByte(bytes, ref pos, out byte dj))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, $"DJNZ ${(ushort)(address + pos + (sbyte)dj):X4}");
                            case 3:
                                if (!TryReadByte(bytes, ref pos, out byte jr))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, $"JR ${(ushort)(address + pos + (sbyte)jr):X4}");
                            default:
                                if (!TryReadByte(bytes, ref pos, out byte jrc))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, $"JR {Decode.ConditionNames[y - 4]},${(ushort)(address + pos + (sbyte)jrc):X4}");
                        }
                    case 1:
                        if (q == 0)
                        {
                            if (!TryReadWord(bytes, ref pos, out ushort nn))
                            {
                                return Truncated(bytes, address);
                            }

                            string rp = index != IndexMode.None && p == 2 ? idxName : Decode.Reg16SpNames[p];
                            return new DisassembledInstruction(address, pos, $"LD {rp},${nn:X4}");
                        }
                        else
                        {
                            string dst = index != IndexMode.None ? idxName : "HL";
                            string src = index != IndexMode.None && p == 2 ? idxName : Decode.Reg16SpNames[p];
                            return new DisassembledInstruction(address, pos, $"ADD {dst},{src}");
                        }
                    case 2:
                        switch (p)
                        {
                            case 0: return new DisassembledInstruction(address, pos, q == 0 ? "LD (BC),A" : "LD A,(BC)");
                            case 1: return new DisassembledInstruction(address, pos, q == 0 ? "LD (DE),A" : "LD A,(DE)");
                            case 2:
                                if (!TryReadWord(bytes, ref pos, out ushort addrHl))
                                {
                                    return Truncated(bytes, address);
                                }

                                string hlOrIdx = index != IndexMode.None ? idxName : "HL";
                                return new DisassembledInstruction(address, pos, q == 0 ? $"LD (${addrHl:X4}),{hlOrIdx}" : $"LD {hlOrIdx},(${addrHl:X4})");
                            default:
                                if (!TryReadWord(bytes, ref pos, out ushort addrA))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, q == 0 ? $"LD (${addrA:X4}),A" : $"LD A,(${addrA:X4})");
                        }
                    case 3:
                        {
                            string rp = index != IndexMode.None && p == 2 ? idxName : Decode.Reg16SpNames[p];
                            return new DisassembledInstruction(address, pos, $"{(q == 0 ? "INC" : "DEC")} {rp}");
                        }
                    case 4:
                    case 5:
                        {
                            string opName = z == 4 ? "INC" : "DEC";
                            if (!TryFormatReg8(bytes, ref pos, y, index, allowIndexHalves: true, out string reg))
                            {
                                return Truncated(bytes, address);
                            }

                            return new DisassembledInstruction(address, pos, $"{opName} {reg}");
                        }
                    case 6:
                        {
                            if (!TryFormatReg8(bytes, ref pos, y, index, allowIndexHalves: true, out string reg))
                            {
                                return Truncated(bytes, address);
                            }

                            if (!TryReadByte(bytes, ref pos, out byte imm))
                            {
                                return Truncated(bytes, address);
                            }

                            return new DisassembledInstruction(address, pos, $"LD {reg},${imm:X2}");
                        }
                    default:
                        string accOp = y switch
                        {
                            0 => "RLCA",
                            1 => "RRCA",
                            2 => "RLA",
                            3 => "RRA",
                            4 => "DAA",
                            5 => "CPL",
                            6 => "SCF",
                            _ => "CCF",
                        };
                        return new DisassembledInstruction(address, pos, accOp);
                }

            case 1:
                if (y == 6 && z == 6)
                {
                    return new DisassembledInstruction(address, pos, "HALT");
                }
                else
                {
                    bool hasMem = y == 6 || z == 6;
                    bool halves = index != IndexMode.None && !hasMem;
                    if (!TryFormatReg8(bytes, ref pos, y, hasMem ? index : (halves ? index : IndexMode.None), halves, out string dst) ||
                        !TryFormatReg8(bytes, ref pos, z, hasMem ? index : (halves ? index : IndexMode.None), halves, out string src))
                    {
                        return Truncated(bytes, address);
                    }

                    return new DisassembledInstruction(address, pos, $"LD {dst},{src}");
                }

            case 2:
                {
                    if (!TryFormatReg8(bytes, ref pos, z, index, allowIndexHalves: true, out string src))
                    {
                        return Truncated(bytes, address);
                    }

                    return new DisassembledInstruction(address, pos, FormatAlu(y, src));
                }

            default:
                switch (z)
                {
                    case 0:
                        return new DisassembledInstruction(address, pos, $"RET {Decode.ConditionNames[y]}");
                    case 1:
                        if (q == 0)
                        {
                            string rp = index != IndexMode.None && p == 2 ? idxName : Decode.Reg16AfNames[p];
                            return new DisassembledInstruction(address, pos, $"POP {rp}");
                        }

                        return p switch
                        {
                            0 => new DisassembledInstruction(address, pos, "RET"),
                            1 => new DisassembledInstruction(address, pos, "EXX"),
                            2 => new DisassembledInstruction(address, pos, $"JP ({(index != IndexMode.None ? idxName : "HL")})"),
                            _ => new DisassembledInstruction(address, pos, $"LD SP,{(index != IndexMode.None ? idxName : "HL")}"),
                        };
                    case 2:
                        if (!TryReadWord(bytes, ref pos, out ushort jpcc))
                        {
                            return Truncated(bytes, address);
                        }

                        return new DisassembledInstruction(address, pos, $"JP {Decode.ConditionNames[y]},${jpcc:X4}");
                    case 3:
                        switch (y)
                        {
                            case 0:
                                if (!TryReadWord(bytes, ref pos, out ushort jp))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, $"JP ${jp:X4}");
                            case 2:
                                if (!TryReadByte(bytes, ref pos, out byte outPort))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, $"OUT (${outPort:X2}),A");
                            case 3:
                                if (!TryReadByte(bytes, ref pos, out byte inPort))
                                {
                                    return Truncated(bytes, address);
                                }

                                return new DisassembledInstruction(address, pos, $"IN A,(${inPort:X2})");
                            case 4:
                                return new DisassembledInstruction(address, pos, $"EX (SP),{(index != IndexMode.None ? idxName : "HL")}");
                            case 5:
                                return new DisassembledInstruction(address, pos, "EX DE,HL");
                            case 6:
                                return new DisassembledInstruction(address, pos, "DI");
                            default:
                                return new DisassembledInstruction(address, pos, "EI");
                        }
                    case 4:
                        if (!TryReadWord(bytes, ref pos, out ushort callcc))
                        {
                            return Truncated(bytes, address);
                        }

                        return new DisassembledInstruction(address, pos, $"CALL {Decode.ConditionNames[y]},${callcc:X4}");
                    case 5:
                        if (q == 0)
                        {
                            string rp = index != IndexMode.None && p == 2 ? idxName : Decode.Reg16AfNames[p];
                            return new DisassembledInstruction(address, pos, $"PUSH {rp}");
                        }

                        if (!TryReadWord(bytes, ref pos, out ushort call))
                        {
                            return Truncated(bytes, address);
                        }

                        return new DisassembledInstruction(address, pos, $"CALL ${call:X4}");
                    case 6:
                        if (!TryReadByte(bytes, ref pos, out byte n))
                        {
                            return Truncated(bytes, address);
                        }

                        return new DisassembledInstruction(address, pos, FormatAlu(y, $"${n:X2}"));
                    default:
                        return new DisassembledInstruction(address, pos, $"RST ${y * 8:X2}");
                }
        }
    }

    private static string FormatAlu(int y, string operand) =>
        Decode.AluNames[y].EndsWith(',')
            ? $"{Decode.AluNames[y]}{operand}"
            : $"{Decode.AluNames[y]} {operand}";

    private static bool TryFormatReg8(
        ReadOnlySpan<byte> bytes,
        ref int pos,
        int regIndex,
        IndexMode index,
        bool allowIndexHalves,
        out string formatted)
    {
        if (index != IndexMode.None && regIndex == 6)
        {
            if (!TryReadByte(bytes, ref pos, out byte disp))
            {
                formatted = string.Empty;
                return false;
            }

            formatted = FormatIndexMem(index, (sbyte)disp);
            return true;
        }

        if (index != IndexMode.None && allowIndexHalves && regIndex is 4 or 5)
        {
            formatted = index == IndexMode.Ix ? Decode.Reg8NamesIx[regIndex] : Decode.Reg8NamesIy[regIndex];
            return true;
        }

        formatted = Decode.Reg8Names[regIndex];
        return true;
    }

    private static string FormatIndexMem(IndexMode index, sbyte disp)
    {
        string reg = index == IndexMode.Ix ? "IX" : "IY";
        return disp >= 0 ? $"({reg}+{disp})" : $"({reg}{disp})";
    }

    private static bool TryReadByte(ReadOnlySpan<byte> bytes, ref int pos, out byte value)
    {
        if (pos >= bytes.Length)
        {
            value = 0;
            return false;
        }

        value = bytes[pos++];
        return true;
    }

    private static bool TryReadWord(ReadOnlySpan<byte> bytes, ref int pos, out ushort value)
    {
        if (pos + 1 >= bytes.Length)
        {
            value = 0;
            return false;
        }

        value = (ushort)(bytes[pos] | (bytes[pos + 1] << 8));
        pos += 2;
        return true;
    }

    private static DisassembledInstruction Truncated(ReadOnlySpan<byte> bytes, ushort address) =>
        new(address, 1, $"DEFB ${bytes[0]:X2}");
}

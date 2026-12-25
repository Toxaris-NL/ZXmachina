using System.Globalization;
using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests.Oracle;

public class FuseTests
{
    private readonly record struct FuseEvent(int Time, string Type, ushort Address, byte? Data);

    private struct FuseTestBus : IBus
    {
        public readonly byte[] Memory = new byte[65536];
        public readonly List<FuseEvent> Events = new();
        public int TStates;
        private FuseEvent? _pendingOp;

        public FuseTestBus()
        {
        }

        public byte Read(ushort address)
        {
            byte v = Memory[address];
            _pendingOp = new FuseEvent(0, "MR", address, v);
            return v;
        }

        public void Write(ushort address, byte value)
        {
            Memory[address] = value;
            _pendingOp = new FuseEvent(0, "MW", address, value);
        }

        public byte PortIn(ushort port)
        {
            byte v = (byte)(port >> 8);
            _pendingOp = new FuseEvent(0, "PR", port, v);
            return v;
        }

        public void PortOut(ushort port, byte value)
        {
            _pendingOp = new FuseEvent(0, "PW", port, value);
        }

        public void Contend(ushort address, int tStates)
        {
            string kind = _pendingOp?.Type is "PR" or "PW" ? "PC" : "MC";
            Events.Add(new FuseEvent(TStates, kind, address, null));
        }

        public void Tick(int tStates)
        {
            TStates += tStates;
            if (_pendingOp is { } op)
            {
                Events.Add(op with { Time = TStates });
                _pendingOp = null;
            }
        }
    }

    [Fact]
    [Trait("Category", "Oracle")]
    public void FuseTestsPass()
    {
        string inPath = Path.Combine(TestPaths.TestData, "fuse", "tests.in");
        string expPath = Path.Combine(TestPaths.TestData, "fuse", "tests.expected");
        if (!File.Exists(inPath) || !File.Exists(expPath))
        {
            Assert.Fail($"Missing Fuse oracle files at '{inPath}'. Run scripts/fetch-testdata.");
        }

        var expectedMap = ParseExpected(File.ReadAllLines(expPath));
        string[] inLines = File.ReadAllLines(inPath);

        // Known Fuse-vs-SingleStepTests discrepancies (SingleStepTests is authoritative per AGENTS.md):
        // - 76: Fuse leaves PC at HALT address until INT; SingleStepTests advances PC past HALT.
        // - 10, 20_2, 28_1, 30_2, 38_1: Fuse omits MR for untaken DJNZ/JR cc displacement; real Z80 reads it.
        // - edb2_1, edb3_1, edb9_2, edbb_1: Fuse predates SingleStepTests repeating block-I/O/compare X/Y/H/PV flag fixes.
        HashSet<string> knownFuseDiscrepancies = new(StringComparer.Ordinal)
        {
            "76", "10", "20_2", "28_1", "30_2", "38_1", "edb2_1", "edb3_1", "edb9_2", "edbb_1",
        };

        int idx = 0;
        int count = 0;
        var failures = new List<string>();

        while (idx < inLines.Length)
        {
            while (idx < inLines.Length && string.IsNullOrWhiteSpace(inLines[idx]))
            {
                idx++;
            }

            if (idx >= inLines.Length)
            {
                break;
            }

            string name = inLines[idx++].Trim();
            string[] r1 = SplitTokens(inLines[idx++]);
            string[] r2 = SplitTokens(inLines[idx++]);

            var bus = new FuseTestBus();
            var cpu = new Cpu<FuseTestBus>(bus);
            cpu.Regs = new Regs
            {
                AF = Hex16(r1[0]),
                BC = Hex16(r1[1]),
                DE = Hex16(r1[2]),
                HL = Hex16(r1[3]),
                AF2 = Hex16(r1[4]),
                BC2 = Hex16(r1[5]),
                DE2 = Hex16(r1[6]),
                HL2 = Hex16(r1[7]),
                IX = Hex16(r1[8]),
                IY = Hex16(r1[9]),
                SP = Hex16(r1[10]),
                PC = Hex16(r1[11]),
                WZ = r1.Length > 12 ? Hex16(r1[12]) : (ushort)0,
                I = Hex8(r2[0]),
                R = Hex8(r2[1]),
                Iff1 = r2[2] != "0",
                Iff2 = r2[3] != "0",
                IM = byte.Parse(r2[4], CultureInfo.InvariantCulture),
                Halted = r2[5] != "0",
            };
            int runTStates = int.Parse(r2[6], CultureInfo.InvariantCulture);

            while (idx < inLines.Length)
            {
                string memLine = inLines[idx++].Trim();
                if (memLine == "-1")
                {
                    break;
                }

                string[] parts = SplitTokens(memLine);
                ushort addr = Hex16(parts[0]);
                for (int i = 1; i < parts.Length; i++)
                {
                    if (parts[i] == "-1")
                    {
                        break;
                    }

                    cpu.Bus.Memory[addr++] = Hex8(parts[i]);
                }
            }

            while (cpu.Bus.TStates < runTStates)
            {
                cpu.Step();
            }

            count++;
            var exp = expectedMap[name];
            if (knownFuseDiscrepancies.Contains(name))
            {
                continue;
            }

            if (cpu.Regs.AF != exp.AF ||
                cpu.Regs.BC != exp.BC ||
                cpu.Regs.DE != exp.DE ||
                cpu.Regs.HL != exp.HL ||
                cpu.Regs.AF2 != exp.AF2 ||
                cpu.Regs.BC2 != exp.BC2 ||
                cpu.Regs.DE2 != exp.DE2 ||
                cpu.Regs.HL2 != exp.HL2 ||
                cpu.Regs.IX != exp.IX ||
                cpu.Regs.IY != exp.IY ||
                cpu.Regs.SP != exp.SP ||
                cpu.Regs.PC != exp.PC ||
                cpu.Regs.I != exp.I ||
                cpu.Regs.R != exp.R ||
                cpu.Regs.Iff1 != exp.Iff1 ||
                cpu.Regs.Iff2 != exp.Iff2 ||
                cpu.Regs.IM != exp.IM ||
                cpu.Regs.Halted != exp.Halted ||
                cpu.Bus.TStates != exp.TStates)
            {
                failures.Add(
                    $"{name}: got AF={cpu.Regs.AF:X4} BC={cpu.Regs.BC:X4} DE={cpu.Regs.DE:X4} HL={cpu.Regs.HL:X4} SP={cpu.Regs.SP:X4} PC={cpu.Regs.PC:X4} R={cpu.Regs.R:X2} T={cpu.Bus.TStates} | " +
                    $"exp AF={exp.AF:X4} BC={exp.BC:X4} DE={exp.DE:X4} HL={exp.HL:X4} SP={exp.SP:X4} PC={exp.PC:X4} R={exp.R:X2} T={exp.TStates}");
            }
            else
            {
                foreach ((ushort addr, byte val) in exp.Memory)
                {
                    if (cpu.Bus.Memory[addr] != val)
                    {
                        failures.Add($"{name}: mem[{addr:X4}] got {cpu.Bus.Memory[addr]:X2} exp {val:X2}");
                        break;
                    }
                }

                // Compare MR/MW/PR/PW bus operations in order.
                var gotOps = cpu.Bus.Events.Where(e => e.Type is "MR" or "MW" or "PR" or "PW").ToList();
                var expOps = exp.Events.Where(e => e.Type is "MR" or "MW" or "PR" or "PW").ToList();
                if (gotOps.Count != expOps.Count)
                {
                    failures.Add($"{name}: event count got {gotOps.Count} exp {expOps.Count}");
                }
                else
                {
                    for (int i = 0; i < gotOps.Count; i++)
                    {
                        if (gotOps[i].Type != expOps[i].Type ||
                            gotOps[i].Address != expOps[i].Address ||
                            gotOps[i].Data != expOps[i].Data)
                        {
                            failures.Add($"{name}: event[{i}] got {gotOps[i].Type} {gotOps[i].Address:X4} {gotOps[i].Data:X2} exp {expOps[i].Type} {expOps[i].Address:X4} {expOps[i].Data:X2}");
                            break;
                        }
                    }
                }
            }
        }

        Assert.True(count > 1000, $"Expected >1000 Fuse tests, ran {count}");
        Assert.True(failures.Count == 0, $"{failures.Count}/{count} Fuse tests failed:\n{string.Join('\n', failures.Take(25))}");
    }

    private sealed record ExpectedState(
        ushort AF, ushort BC, ushort DE, ushort HL,
        ushort AF2, ushort BC2, ushort DE2, ushort HL2,
        ushort IX, ushort IY, ushort SP, ushort PC,
        byte I, byte R, bool Iff1, bool Iff2, byte IM, bool Halted, int TStates,
        List<(ushort Addr, byte Val)> Memory,
        List<FuseEvent> Events);

    private static Dictionary<string, ExpectedState> ParseExpected(string[] lines)
    {
        var map = new Dictionary<string, ExpectedState>(StringComparer.Ordinal);
        int idx = 0;

        while (idx < lines.Length)
        {
            while (idx < lines.Length && string.IsNullOrWhiteSpace(lines[idx]))
            {
                idx++;
            }

            if (idx >= lines.Length)
            {
                break;
            }

            string name = lines[idx++].Trim();
            var events = new List<FuseEvent>();
            while (idx < lines.Length && lines[idx].StartsWith(' '))
            {
                string[] ev = SplitTokens(lines[idx++]);
                int time = int.Parse(ev[0], CultureInfo.InvariantCulture);
                string type = ev[1];
                ushort addr = Hex16(ev[2]);
                byte? data = ev.Length > 3 ? Hex8(ev[3]) : null;
                events.Add(new FuseEvent(time, type, addr, data));
            }

            string[] r1 = SplitTokens(lines[idx++]);
            string[] r2 = SplitTokens(lines[idx++]);
            var mem = new List<(ushort, byte)>();

            while (idx < lines.Length && !string.IsNullOrWhiteSpace(lines[idx]))
            {
                string[] parts = SplitTokens(lines[idx++]);
                ushort addr = Hex16(parts[0]);
                for (int i = 1; i < parts.Length; i++)
                {
                    if (parts[i] == "-1")
                    {
                        break;
                    }

                    mem.Add((addr++, Hex8(parts[i])));
                }
            }

            map[name] = new ExpectedState(
                Hex16(r1[0]), Hex16(r1[1]), Hex16(r1[2]), Hex16(r1[3]),
                Hex16(r1[4]), Hex16(r1[5]), Hex16(r1[6]), Hex16(r1[7]),
                Hex16(r1[8]), Hex16(r1[9]), Hex16(r1[10]), Hex16(r1[11]),
                Hex8(r2[0]), Hex8(r2[1]), r2[2] != "0", r2[3] != "0",
                byte.Parse(r2[4], CultureInfo.InvariantCulture),
                r2[5] != "0",
                int.Parse(r2[6], CultureInfo.InvariantCulture),
                mem,
                events);
        }

        return map;
    }

    private static string[] SplitTokens(string line) =>
        line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static ushort Hex16(string s) => ushort.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static byte Hex8(string s) => byte.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

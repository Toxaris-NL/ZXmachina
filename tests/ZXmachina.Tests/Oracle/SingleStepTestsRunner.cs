using System.Text.Json;
using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests.Oracle;

public class SingleStepTestsRunner
{
    private readonly record struct BusOp(char Kind, ushort Address, byte Data);

    private struct SstBus : IBus
    {
        public readonly Dictionary<ushort, byte> Ram = new();
        public readonly List<BusOp> Ops = new(16);
        public readonly Queue<(ushort Port, byte Value)> PortReads = new();
        public int TStates;

        public SstBus()
        {
        }

        public byte Read(ushort address)
        {
            byte val = Ram.GetValueOrDefault(address, (byte)0);
            Ops.Add(new BusOp('R', address, val));
            return val;
        }

        public void Write(ushort address, byte value)
        {
            Ram[address] = value;
            Ops.Add(new BusOp('W', address, value));
        }

        public byte PortIn(ushort port)
        {
            byte val = PortReads.Count > 0 ? PortReads.Dequeue().Value : (byte)0xFF;
            Ops.Add(new BusOp('I', port, val));
            return val;
        }

        public void PortOut(ushort port, byte value)
        {
            Ops.Add(new BusOp('O', port, value));
        }

        public void Tick(int tStates) => TStates += tStates;
    }

    [Fact]
    [Trait("Category", "Oracle")]
    public void SingleStepTestsV1Pass()
    {
        string v1Dir = Path.Combine(TestPaths.TestData, "singlesteptests", "v1");
        if (!Directory.Exists(v1Dir))
        {
            Assert.Fail($"Missing SingleStepTests directory '{v1Dir}'. Run scripts/fetch-testdata.");
        }

        string[] files = Directory.GetFiles(v1Dir, "*.json");
        Array.Sort(files, StringComparer.Ordinal);
        Assert.True(files.Length > 1000, $"Expected >1000 SingleStepTests files, found {files.Length}");

        int totalTests = 0;
        var failures = new List<string>();

        foreach (string file in files)
        {
            using FileStream fs = File.OpenRead(file);
            using JsonDocument doc = JsonDocument.Parse(fs);

            foreach (JsonElement test in doc.RootElement.EnumerateArray())
            {
                totalTests++;
                if (failures.Count >= 30)
                {
                    break;
                }

                string? failure = RunOne(test);
                if (failure is not null)
                {
                    failures.Add($"{Path.GetFileName(file)} {test.GetProperty("name").GetString()}: {failure}");
                }
            }

            if (failures.Count >= 30)
            {
                break;
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} SingleStepTests failed (out of {totalTests} checked):\n{string.Join('\n', failures)}");
    }

    private static string? RunOne(JsonElement test)
    {
        JsonElement init = test.GetProperty("initial");
        var bus = new SstBus();

        foreach (JsonElement entry in init.GetProperty("ram").EnumerateArray())
        {
            ushort addr = (ushort)entry[0].GetInt32();
            byte val = (byte)entry[1].GetInt32();
            bus.Ram[addr] = val;
        }

        if (test.TryGetProperty("ports", out JsonElement ports))
        {
            foreach (JsonElement p in ports.EnumerateArray())
            {
                if (p[2].GetString() == "r")
                {
                    bus.PortReads.Enqueue(((ushort)p[0].GetInt32(), (byte)p[1].GetInt32()));
                }
            }
        }

        var cpu = new Cpu<SstBus>(bus);
        cpu.Regs = new Regs
        {
            PC = (ushort)init.GetProperty("pc").GetInt32(),
            SP = (ushort)init.GetProperty("sp").GetInt32(),
            AF = (ushort)((init.GetProperty("a").GetInt32() << 8) | init.GetProperty("f").GetInt32()),
            BC = (ushort)((init.GetProperty("b").GetInt32() << 8) | init.GetProperty("c").GetInt32()),
            DE = (ushort)((init.GetProperty("d").GetInt32() << 8) | init.GetProperty("e").GetInt32()),
            HL = (ushort)((init.GetProperty("h").GetInt32() << 8) | init.GetProperty("l").GetInt32()),
            I = (byte)init.GetProperty("i").GetInt32(),
            R = (byte)init.GetProperty("r").GetInt32(),
            EiPending = init.GetProperty("ei").GetInt32() != 0,
            WZ = (ushort)init.GetProperty("wz").GetInt32(),
            IX = (ushort)init.GetProperty("ix").GetInt32(),
            IY = (ushort)init.GetProperty("iy").GetInt32(),
            AF2 = (ushort)init.GetProperty("af_").GetInt32(),
            BC2 = (ushort)init.GetProperty("bc_").GetInt32(),
            DE2 = (ushort)init.GetProperty("de_").GetInt32(),
            HL2 = (ushort)init.GetProperty("hl_").GetInt32(),
            IM = (byte)init.GetProperty("im").GetInt32(),
            Q = (byte)init.GetProperty("q").GetInt32(),
            Iff1 = init.GetProperty("iff1").GetInt32() != 0,
            Iff2 = init.GetProperty("iff2").GetInt32() != 0,
        };

        // Note: SingleStepTests 'ei' in initial is 1 when EI was NOT just executed? No, check Step:
        // In SingleStepTests, Step() clears EiPending; if initial ei==1, it's ignored for single-step instruction execution.
        cpu.Step();

        JsonElement fin = test.GetProperty("final");
        ushort expAf = (ushort)((fin.GetProperty("a").GetInt32() << 8) | fin.GetProperty("f").GetInt32());
        ushort expBc = (ushort)((fin.GetProperty("b").GetInt32() << 8) | fin.GetProperty("c").GetInt32());
        ushort expDe = (ushort)((fin.GetProperty("d").GetInt32() << 8) | fin.GetProperty("e").GetInt32());
        ushort expHl = (ushort)((fin.GetProperty("h").GetInt32() << 8) | fin.GetProperty("l").GetInt32());
        ushort expPc = (ushort)fin.GetProperty("pc").GetInt32();
        ushort expSp = (ushort)fin.GetProperty("sp").GetInt32();
        ushort expIx = (ushort)fin.GetProperty("ix").GetInt32();
        ushort expIy = (ushort)fin.GetProperty("iy").GetInt32();
        ushort expAf2 = (ushort)fin.GetProperty("af_").GetInt32();
        ushort expBc2 = (ushort)fin.GetProperty("bc_").GetInt32();
        ushort expDe2 = (ushort)fin.GetProperty("de_").GetInt32();
        ushort expHl2 = (ushort)fin.GetProperty("hl_").GetInt32();
        byte expI = (byte)fin.GetProperty("i").GetInt32();
        byte expR = (byte)fin.GetProperty("r").GetInt32();
        ushort expWz = (ushort)fin.GetProperty("wz").GetInt32();
        bool expIff1 = fin.GetProperty("iff1").GetInt32() != 0;
        bool expIff2 = fin.GetProperty("iff2").GetInt32() != 0;
        byte expIm = (byte)fin.GetProperty("im").GetInt32();
        bool expEi = fin.GetProperty("ei").GetInt32() != 0;
        byte expQ = (byte)fin.GetProperty("q").GetInt32();

        if (cpu.Regs.AF != expAf || cpu.Regs.BC != expBc || cpu.Regs.DE != expDe || cpu.Regs.HL != expHl ||
            cpu.Regs.PC != expPc || cpu.Regs.SP != expSp || cpu.Regs.IX != expIx || cpu.Regs.IY != expIy ||
            cpu.Regs.AF2 != expAf2 || cpu.Regs.BC2 != expBc2 || cpu.Regs.DE2 != expDe2 || cpu.Regs.HL2 != expHl2 ||
            cpu.Regs.I != expI || cpu.Regs.R != expR || cpu.Regs.WZ != expWz ||
            cpu.Regs.Iff1 != expIff1 || cpu.Regs.Iff2 != expIff2 || cpu.Regs.IM != expIm ||
            cpu.Regs.EiPending != expEi || cpu.Regs.Q != expQ)
        {
            return $"regs mismatch: got AF={cpu.Regs.AF:X4} BC={cpu.Regs.BC:X4} DE={cpu.Regs.DE:X4} HL={cpu.Regs.HL:X4} PC={cpu.Regs.PC:X4} SP={cpu.Regs.SP:X4} IX={cpu.Regs.IX:X4} IY={cpu.Regs.IY:X4} R={cpu.Regs.R:X2} WZ={cpu.Regs.WZ:X4} Q={cpu.Regs.Q:X2} EI={cpu.Regs.EiPending} | " +
                   $"exp AF={expAf:X4} BC={expBc:X4} DE={expDe:X4} HL={expHl:X4} PC={expPc:X4} SP={expSp:X4} IX={expIx:X4} IY={expIy:X4} R={expR:X2} WZ={expWz:X4} Q={expQ:X2} EI={expEi}";
        }

        foreach (JsonElement entry in fin.GetProperty("ram").EnumerateArray())
        {
            ushort addr = (ushort)entry[0].GetInt32();
            byte expVal = (byte)entry[1].GetInt32();
            byte gotVal = cpu.Bus.Ram.GetValueOrDefault(addr, (byte)0);
            if (gotVal != expVal)
            {
                return $"ram[{addr:X4}] got {gotVal:X2} exp {expVal:X2}";
            }
        }

        JsonElement cycles = test.GetProperty("cycles");
        int expT = cycles.GetArrayLength();
        if (cpu.Bus.TStates != expT)
        {
            return $"tstates got {cpu.Bus.TStates} exp {expT}";
        }

        int opIdx = 0;
        foreach (JsonElement cyc in cycles.EnumerateArray())
        {
            string pins = cyc[2].GetString()!;
            char kind = pins switch
            {
                "r-m-" => 'R',
                "-wm-" => 'W',
                "r--i" => 'I',
                "-w-i" => 'O',
                _ => '\0',
            };

            if (kind == '\0')
            {
                continue;
            }

            if (opIdx >= cpu.Bus.Ops.Count)
            {
                return $"missing bus op {kind} at {cyc[0].GetInt32():X4}";
            }

            BusOp got = cpu.Bus.Ops[opIdx++];
            ushort expAddr = (ushort)cyc[0].GetInt32();
            if (got.Kind != kind || got.Address != expAddr)
            {
                return $"bus op[{opIdx - 1}] got {got.Kind}@{got.Address:X4} exp {kind}@{expAddr:X4}";
            }

            if (cyc[1].ValueKind == JsonValueKind.Number)
            {
                byte expData = (byte)cyc[1].GetInt32();
                if (got.Data != expData)
                {
                    return $"bus op[{opIdx - 1}] data got {got.Data:X2} exp {expData:X2}";
                }
            }
        }

        if (opIdx != cpu.Bus.Ops.Count)
        {
            return $"extra bus ops: got {cpu.Bus.Ops.Count} exp {opIdx}";
        }

        return null;
    }
}

using System.Text;
using ZXmachina.Core;
using ZXmachina.Core.Z80;

namespace ZXmachina.Tests.Oracle;

public class ZexTests
{
    [Fact]
    [Trait("Category", "Oracle")]
    public void ZexDocPassesCompletely() => RunZex("zexdoc.com");

    [Fact]
    [Trait("Category", "Oracle")]
    public void ZexAllPassesCompletely() => RunZex("zexall.com");

    private static void RunZex(string fileName)
    {
        string path = Path.Combine(TestPaths.TestData, "zex", fileName);
        if (!File.Exists(path))
        {
            Assert.Fail($"Missing oracle file '{path}'. Place {fileName} in testdata/zex/ (see docs/TESTING.md).");
        }

        byte[] image = File.ReadAllBytes(path);
        var flat = new FlatBus();
        Array.Copy(image, 0, flat.Memory, 0x0100, image.Length);

        // Minimal CP/M page 0: JP 0x0000 at 0x0000, RET at 0x0005 (intercepted before step).
        flat.Memory[0x0000] = 0xC3;
        flat.Memory[0x0005] = 0xC9;

        var cpu = new Cpu<FlatBusRef>(new FlatBusRef(flat));
        cpu.Regs.PC = 0x0100;
        cpu.Regs.SP = 0xF000;

        var output = new StringBuilder();
        const long maxSteps = 20_000_000_000L;
        long steps = 0;

        while (cpu.Regs.PC != 0x0000 && steps < maxSteps)
        {
            if (cpu.Regs.PC == 0x0005)
            {
                byte fn = (byte)cpu.Regs.BC;
                if (fn == 2)
                {
                    output.Append((char)(byte)cpu.Regs.DE);
                }
                else if (fn == 9)
                {
                    ushort addr = cpu.Regs.DE;
                    while (true)
                    {
                        byte ch = flat.Memory[addr++];
                        if (ch == (byte)'$')
                        {
                            break;
                        }

                        output.Append((char)ch);
                    }
                }

                byte lo = flat.Memory[cpu.Regs.SP++];
                byte hi = flat.Memory[cpu.Regs.SP++];
                cpu.Regs.PC = (ushort)(lo | (hi << 8));
                continue;
            }

            cpu.Step();
            steps++;
        }

        Assert.True(cpu.Regs.PC == 0x0000, $"Did not reach warm boot (PC=0x{cpu.Regs.PC:X4}, steps={steps}). Output:\n{output}");
        string text = output.ToString();
        Assert.DoesNotContain("ERROR", text, StringComparison.Ordinal);
        Assert.Contains("Tests complete", text, StringComparison.Ordinal);
    }
}

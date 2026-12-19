using ZXmachina.Core.Z80;

namespace ZXmachina.Tests;

public class DisassemblerTests
{
    [Fact]
    public void DisassemblesIndexedCbInstructionPerSpec()
    {
        var result = Disassembler.Disassemble([0xDD, 0xCB, 0x05, 0x06], 0x1000);
        Assert.Equal("RLC (IX+5)", result.Text);
        Assert.Equal(4, result.Length);
        Assert.Equal(0x1000, result.Address);
    }

    [Fact]
    public void DisassemblesCommonAndUndocumentedInstructions()
    {
        Assert.Equal(("NOP", 1), Dis(0x00));
        Assert.Equal(("LD HL,$1234", 3), Dis(0x21, 0x34, 0x12));
        Assert.Equal(("JR $1005", 2), Dis(0x18, 0x03));
        Assert.Equal(("SLL B", 2), Dis(0xCB, 0x30));
        Assert.Equal(("IN F,(C)", 2), Dis(0xED, 0x70));
        Assert.Equal(("LDIR", 2), Dis(0xED, 0xB0));
        Assert.Equal(("LD H,(IX-2)", 3), Dis(0xDD, 0x66, 0xFE));
        Assert.Equal(("INC IXH", 2), Dis(0xDD, 0x24));
    }

    private static (string Text, int Length) Dis(params byte[] bytes)
    {
        var r = Disassembler.Disassemble(bytes, 0x1000);
        return (r.Text, r.Length);
    }
}

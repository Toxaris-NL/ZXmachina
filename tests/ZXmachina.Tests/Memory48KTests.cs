using ZXmachina.Core.Memory;

namespace ZXmachina.Tests;

public class Memory48KTests
{
    [Fact]
    public void RejectsWrongRomSizeNamingFile()
    {
        var mem = new Memory48K();
        var ex = Assert.Throws<ArgumentException>(() => mem.LoadRom(new byte[8192], "bad.rom"));
        Assert.Contains("bad.rom", ex.Message, StringComparison.Ordinal);
        Assert.Contains("8192", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CpuWriteToRomIsIgnoredAndRamIsWritable()
    {
        var mem = new Memory48K();
        var rom = new byte[Memory48K.RomSize];
        rom[0x1000] = 0xAA;
        mem.LoadRom(rom, "test.rom");

        mem.Write(0x1000, 0x55);
        Assert.Equal(0xAA, mem.Read(0x1000));

        mem.Write(0x4000, 0x42);
        mem.Write(0xFFFF, 0x99);
        Assert.Equal(0x42, mem.Read(0x4000));
        Assert.Equal(0x99, mem.Read(0xFFFF));
    }

    [Fact]
    public void PokeRespectsRomWritableFlag()
    {
        var mem = new Memory48K();
        var rom = new byte[Memory48K.RomSize];
        rom[0x0000] = 0xF3;
        mem.LoadRom(rom);

        Assert.False(mem.Poke(0x0000, 0x00, romWritable: false));
        Assert.Equal(0xF3, mem.Peek(0x0000));

        Assert.True(mem.Poke(0x0000, 0x00, romWritable: true));
        Assert.Equal(0x00, mem.Peek(0x0000));
    }
}

using ZXmachina.Core;
using ZXmachina.Core.Memory;

namespace ZXmachina.Tests;

public class MachineTests
{
    [Fact]
    public void RunFrameConsumes69888TStatesWithExactNopStream()
    {
        var rom = new byte[Memory48K.RomSize]; // All 0x00 (NOP = 4 T-states; 69888 / 4 = 17472 exact)
        var machine = new Machine(rom);

        machine.RunFrame();

        Assert.Equal(69_888L, machine.Ula.AbsoluteTState);
        Assert.Equal(0, machine.Ula.FrameTState);
        Assert.Equal(1L, machine.Ula.FrameCount);
    }

    [Fact]
    public void RunFrameCarriesSingleInstructionOvershoot()
    {
        var rom = new byte[Memory48K.RomSize];
        // Fill ROM and RAM with 0x21 (LD HL, nn = 10 T-states; 69888 % 10 = 8, so 6989 * 10 = 69890, overshoot = 2)
        Array.Fill(rom, (byte)0x21);
        var machine = new Machine(rom);
        for (int addr = 0x4000; addr <= 0xFFFF; addr++)
        {
            machine.Poke((ushort)addr, 0x21);
        }

        machine.RunFrame();

        Assert.Equal(69_890L, machine.Ula.AbsoluteTState);
        Assert.Equal(2, machine.Ula.FrameTState);
    }

    [Fact]
    public void PeekAndPokeDoNotAdvanceTStates()
    {
        var machine = new Machine(new byte[Memory48K.RomSize]);
        Assert.True(machine.Poke(0x8000, 0xAB));
        Assert.Equal(0xAB, machine.Peek(0x8000));
        Assert.Equal(0L, machine.Ula.AbsoluteTState);
        Assert.Equal(0, machine.Ula.FrameTState);
    }

    [Fact]
    public void HandBuiltRamProgramRendersBorderAndBitmap()
    {
        var rom = new byte[Memory48K.RomSize];
        // JP 0x8000 at 0x0000
        rom[0] = 0xC3;
        rom[1] = 0x00;
        rom[2] = 0x80;

        var machine = new Machine(rom);
        // Program at 0x8000:
        // LD A, 0x02; OUT (0xFE), A  -> red border (2)
        // LD A, 0xFF; LD (0x4000), A -> 8 ink pixels at top-left
        // LD A, 0x01; LD (0x5800), A -> blue ink (1) on black paper (0)
        // HALT
        byte[] prog =
        [
            0x3E, 0x02, 0xD3, 0xFE,
            0x3E, 0xFF, 0x32, 0x00, 0x40,
            0x3E, 0x01, 0x32, 0x00, 0x58,
            0x76,
        ];
        for (int i = 0; i < prog.Length; i++)
        {
            machine.Poke((ushort)(0x8000 + i), prog[i]);
        }

        machine.RunFrame();

        // Border pixel at (0, 0) should be red (2)
        Assert.Equal(0xFFD70000u, machine.Framebuffer[0]);
        // First active pixel at (48, 48) should be blue (1)
        int activeIdx = (48 * machine.FrameWidth) + 48;
        Assert.Equal(0xFF0000D7u, machine.Framebuffer[activeIdx]);
    }

    [Fact]
    public void BootScreenRendersSinclairCopyrightAndMatchesGolden()
    {
        string romPath = Path.Combine(TestPaths.Roms, "spec48.rom");
        if (!File.Exists(romPath))
        {
            Assert.Fail($"Missing ROM '{romPath}'.");
        }

        byte[] rom = File.ReadAllBytes(romPath);
        var machine = new Machine(rom, romPath);
        for (int f = 0; f < 200; f++)
        {
            machine.RunFrame();
        }

        // Verify "(c) 1982 Sinclair Research Ltd" bottom row has black ink pixels on normal white paper.
        int inkPixels = 0;
        for (int y = 48 + 184; y < 48 + 192; y++)
        {
            int rowBase = y * machine.FrameWidth;
            for (int x = 48; x < 48 + 256; x++)
            {
                if (machine.Framebuffer[rowBase + x] == 0xFF000000u)
                {
                    inkPixels++;
                }
            }
        }

        Assert.True(inkPixels > 100, $"Expected copyright text ink pixels, found {inkPixels}.");

        byte[] actualPng = ZXmachina.Control.PngEncoder.Encode(machine.Framebuffer, machine.FrameWidth, machine.FrameHeight);
        string goldenPath = Path.Combine(TestPaths.RepoRoot, "tests", "ZXmachina.Tests", "Golden", "boot48k.png");
        if (Environment.GetEnvironmentVariable("ZXMACHINA_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(goldenPath)!);
            File.WriteAllBytes(goldenPath, actualPng);
        }

        Assert.True(File.Exists(goldenPath), $"Missing golden PNG '{goldenPath}'.");
        byte[] expectedPng = File.ReadAllBytes(goldenPath);
        Assert.Equal(expectedPng, actualPng);
    }
}

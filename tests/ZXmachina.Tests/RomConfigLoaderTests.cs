using ZXmachina.Control;
using ZXmachina.Core.Video;

namespace ZXmachina.Tests;

public class RomConfigLoaderTests
{
    [Fact]
    public void LoadsConfiguredTomlAndAppliesRomOverride()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "zxmachina-cfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempDir, "roms"));
        try
        {
            string romA = Path.Combine(tempDir, "roms", "a.rom");
            string romB = Path.Combine(tempDir, "roms", "b.rom");
            File.WriteAllBytes(romA, new byte[16_384]);
            File.WriteAllBytes(romB, new byte[16_384]);
            File.WriteAllText(Path.Combine(tempDir, "zxmachina.toml"), """
                [rom]
                rom48 = "roms/a.rom"

                [video]
                border = "small"
                palette_normal = 0xD0
                palette_bright = 0xFE
                """);

            LaunchSettings loaded = RomConfigLoader.Load(tempDir);
            Assert.Equal(Path.GetFullPath(romA), Path.GetFullPath(loaded.RomPath));
            Assert.Equal(BorderPreset.Small, loaded.MachineConfig.Border);
            Assert.Equal((byte)0xD0, loaded.MachineConfig.PaletteNormal);
            Assert.Equal((byte)0xFE, loaded.MachineConfig.PaletteBright);

            LaunchSettings overridden = RomConfigLoader.Load(tempDir, "roms/b.rom");
            Assert.Equal(Path.GetFullPath(romB), Path.GetFullPath(overridden.RomPath));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}

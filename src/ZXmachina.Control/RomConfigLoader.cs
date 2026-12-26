using Tomlyn;
using Tomlyn.Model;
using ZXmachina.Core;
using ZXmachina.Core.Video;

namespace ZXmachina.Control;

/// <summary>Resolved startup settings for ROM path and machine configuration.</summary>
public sealed record LaunchSettings(string RomPath, MachineConfig MachineConfig);

/// <summary>Loads ROM path and video defaults from <c>zxmachina.toml</c> with <c>roms/</c> fallback.</summary>
public static class RomConfigLoader
{
    public static LaunchSettings Load(string? baseDirectory = null, string? romOverride = null)
    {
        string baseDir = baseDirectory ?? Directory.GetCurrentDirectory();
        string? configPath = FindConfigFile(baseDir);

        string? romPath = null;
        var border = BorderPreset.Normal;
        byte paletteNormal = 0xD7;
        byte paletteBright = 0xFF;

        if (configPath is not null)
        {
            TomlTable root = TomlSerializer.Deserialize<TomlTable>(File.ReadAllText(configPath)) ?? new TomlTable();
            if (root.TryGetValue("rom", out object? romObj) && romObj is TomlTable romTable &&
                romTable.TryGetValue("rom48", out object? rom48Obj) && rom48Obj is string configuredRom)
            {
                romPath = Path.IsPathRooted(configuredRom)
                    ? configuredRom
                    : Path.Combine(Path.GetDirectoryName(configPath)!, configuredRom);
            }

            if (root.TryGetValue("video", out object? videoObj) && videoObj is TomlTable videoTable)
            {
                if (videoTable.TryGetValue("border", out object? borderObj) && borderObj is string borderStr)
                {
                    border = ParseBorder(borderStr);
                }

                if (videoTable.TryGetValue("palette_normal", out object? normObj) && normObj is long normVal)
                {
                    paletteNormal = (byte)normVal;
                }

                if (videoTable.TryGetValue("palette_bright", out object? brightObj) && brightObj is long brightVal)
                {
                    paletteBright = (byte)brightVal;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(romOverride))
        {
            romPath = Path.IsPathRooted(romOverride)
                ? romOverride
                : Path.Combine(baseDir, romOverride);
        }

        romPath ??= DiscoverFallbackRom(baseDir);

        if (!File.Exists(romPath))
        {
            throw new FileNotFoundException($"ROM file not found: '{romPath}'.", romPath);
        }

        var config = new MachineConfig
        {
            Border = border,
            PaletteNormal = paletteNormal,
            PaletteBright = paletteBright,
        };
        return new LaunchSettings(romPath, config);
    }

    private static string? FindConfigFile(string baseDir)
    {
        string local = Path.Combine(baseDir, "zxmachina.toml");
        if (File.Exists(local))
        {
            return local;
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrEmpty(appData))
        {
            string userConfig = Path.Combine(appData, "zxmachina", "zxmachina.toml");
            if (File.Exists(userConfig))
            {
                return userConfig;
            }
        }

        return null;
    }

    private static string DiscoverFallbackRom(string baseDir)
    {
        string romsDir = Path.Combine(baseDir, "roms");
        string[] candidates = ["spec48.rom", "48.rom"];
        foreach (string name in candidates)
        {
            string path = Path.Combine(romsDir, name);
            if (File.Exists(path))
            {
                return path;
            }
        }

        if (Directory.Exists(romsDir))
        {
            string? first = Directory.GetFiles(romsDir, "*.rom").OrderBy(p => p, StringComparer.Ordinal).FirstOrDefault();
            if (first is not null)
            {
                return first;
            }
        }

        throw new FileNotFoundException(
            $"No zxmachina.toml found and no .rom file found in '{romsDir}'.");
    }

    private static BorderPreset ParseBorder(string value) => value.ToLowerInvariant() switch
    {
        "none" => BorderPreset.None,
        "small" => BorderPreset.Small,
        "normal" => BorderPreset.Normal,
        "full" => BorderPreset.Full,
        _ => throw new ArgumentException($"Invalid video.border value '{value}'. Allowed: none, small, normal, full."),
    };
}

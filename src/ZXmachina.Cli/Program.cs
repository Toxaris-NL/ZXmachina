using ZXmachina.Control;
using ZXmachina.Core;

namespace ZXmachina.Cli;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintUsage();
            return 0;
        }

        if (!string.Equals(args[0], "run", StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"Unknown command '{args[0]}'.");
            PrintUsage();
            return 1;
        }

        string? romPath = null;
        int frames = 200;
        string? screenshotPath = null;

        for (int i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--rom" when i + 1 < args.Length:
                    romPath = args[++i];
                    break;
                case "--frames" when i + 1 < args.Length:
                    if (!int.TryParse(args[++i], out frames) || frames < 0)
                    {
                        Console.Error.WriteLine("Invalid --frames value.");
                        return 1;
                    }

                    break;
                case "--screenshot" when i + 1 < args.Length:
                    screenshotPath = args[++i];
                    break;
                case "-h":
                case "--help":
                    PrintUsage();
                    return 0;
                default:
                    Console.Error.WriteLine($"Unknown or incomplete option '{args[i]}'.");
                    return 1;
            }
        }

        try
        {
            LaunchSettings settings = RomConfigLoader.Load(romOverride: romPath);
            byte[] romBytes = File.ReadAllBytes(settings.RomPath);
            var machine = new Machine(romBytes, settings.RomPath, settings.MachineConfig);

            for (int f = 0; f < frames; f++)
            {
                machine.RunFrame();
            }

            if (!string.IsNullOrWhiteSpace(screenshotPath))
            {
                byte[] png = PngEncoder.Encode(machine.Framebuffer, machine.FrameWidth, machine.FrameHeight);
                string? dir = Path.GetDirectoryName(Path.GetFullPath(screenshotPath));
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllBytes(screenshotPath, png);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: zxmachina run [--rom <file>] [--frames <n>] [--screenshot <out.png>]");
    }
}

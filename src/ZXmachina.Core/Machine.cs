using ZXmachina.Core.Memory;
using ZXmachina.Core.Video;
using ZXmachina.Core.Z80;

namespace ZXmachina.Core;

/// <summary>
/// Headless ZX Spectrum 48K machine wiring <see cref="Cpu{TBus}"/>, <see cref="Memory48K"/>,
/// <see cref="Ula"/>, and <see cref="Renderer"/>.
/// </summary>
public sealed class Machine
{
    /// <summary>Read-only struct bus adapter so <see cref="Cpu{TBus}"/> devirtualises all bus calls.</summary>
    public readonly struct MachineBus(Machine machine) : IBus
    {
        public byte Read(ushort address) => machine.Memory.Read(address);

        public void Write(ushort address, byte value) => machine.Memory.Write(address, value);

        public byte PortIn(ushort port)
        {
            if ((port & 0x01) == 0)
            {
                return machine.Ula.ReadPortFe();
            }

            return 0xFF;
        }

        public void PortOut(ushort port, byte value)
        {
            if ((port & 0x01) == 0)
            {
                machine.Renderer.RenderUpTo(
                    machine.Ula.FrameTState,
                    machine.Memory.ScreenPage,
                    machine.Ula.BorderColor,
                    machine.Ula.FlashInverted);
                machine.Ula.WritePortFe(value);
            }
        }

        public void Tick(int tStates) => machine.Ula.Tick(tStates);
    }

    private readonly Cpu<MachineBus> _cpu;

    public Machine(ReadOnlySpan<byte> romData, string? romName = null, MachineConfig? config = null)
    {
        config ??= new MachineConfig();
        Memory = new Memory48K();
        Memory.LoadRom(romData, romName);
        Ula = new Ula();
        Renderer = new Renderer(config.Border, new Palette(config.PaletteNormal, config.PaletteBright));
        _cpu = new Cpu<MachineBus>(new MachineBus(this));
    }

    public Memory48K Memory { get; }

    public Ula Ula { get; }

    public Renderer Renderer { get; }

    /// <summary>CPU register snapshot (read/write for debugger and tests).</summary>
    public ref Regs Registers => ref _cpu.Regs;

    /// <summary>Framebuffer width in pixels.</summary>
    public int FrameWidth => Renderer.Width;

    /// <summary>Framebuffer height in pixels.</summary>
    public int FrameHeight => Renderer.Height;

    /// <summary>Latest rendered framebuffer (<c>0xAARRGGBB</c>).</summary>
    public ReadOnlySpan<uint> Framebuffer => Renderer.Framebuffer;

    /// <summary>Resets CPU, RAM, and ULA.</summary>
    public void Reset()
    {
        Memory.ClearRam();
        Ula.Reset();
        _cpu.Reset();
        _cpu.Regs.PC = 0x0000;
        Renderer.BeginFrame();
    }

    /// <summary>Executes one 48K frame (69,888 T-states within one-instruction overshoot).</summary>
    public void RunFrame()
    {
        Renderer.BeginFrame();

        while (Ula.FrameTState < Timing.TStatesPerFrame48K)
        {
            _cpu.SetInterrupt(Ula.InterruptActive);
            _cpu.Step();
        }

        Renderer.RenderUpTo(
            Timing.TStatesPerFrame48K,
            Memory.ScreenPage,
            Ula.BorderColor,
            Ula.FlashInverted);
        Ula.EndFrame();
    }

    /// <summary>Debugger memory read (never advances T-states).</summary>
    public byte Peek(ushort address) => Memory.Peek(address);

    /// <summary>Debugger memory write (never advances T-states).</summary>
    public bool Poke(ushort address, byte value, bool romWritable = false) =>
        Memory.Poke(address, value, romWritable);
}

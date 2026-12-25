namespace ZXmachina.Core.Video;

/// <summary>
/// ZX Spectrum 48K ULA state: frame/absolute T-states, 32 T-state frame-start interrupt,
/// port 0xFE I/O latches, and 16-frame flash phase.
/// </summary>
public sealed class Ula
{
    /// <summary>Duration of the ULA frame interrupt pulse in T-states.</summary>
    public const int InterruptLengthTStates = 32;

    /// <summary>Current T-state within the 69,888 T-state frame.</summary>
    public int FrameTState { get; private set; }

    /// <summary>Monotonic absolute T-state counter.</summary>
    public long AbsoluteTState { get; private set; }

    /// <summary>Number of completed frames.</summary>
    public long FrameCount { get; private set; }

    /// <summary>Current border colour (0..7) from port 0xFE bits 0–2.</summary>
    public byte BorderColor { get; private set; }

    /// <summary>MIC output bit (port 0xFE bit 3).</summary>
    public bool MicOut { get; private set; }

    /// <summary>Speaker output bit (port 0xFE bit 4).</summary>
    public bool EarOut { get; private set; }

    /// <summary>True when flashing attributes have ink and paper swapped (toggles every 16 frames).</summary>
    public bool FlashInverted => ((FrameCount >> 4) & 1) != 0;

    /// <summary>True while the ULA is asserting the frame interrupt (T-states 0..31).</summary>
    public bool InterruptActive => FrameTState < InterruptLengthTStates;

    /// <summary>Resets all ULA counters and latches.</summary>
    public void Reset()
    {
        FrameTState = 0;
        AbsoluteTState = 0;
        FrameCount = 0;
        BorderColor = 0;
        MicOut = false;
        EarOut = false;
    }

    /// <summary>Advances the ULA clock by <paramref name="tStates"/>.</summary>
    public void Tick(int tStates)
    {
        FrameTState += tStates;
        AbsoluteTState += tStates;
    }

    /// <summary>Wraps the frame T-state counter by 69,888 (preserving overshoot) and advances <see cref="FrameCount"/>.</summary>
    public void EndFrame()
    {
        FrameTState -= Timing.TStatesPerFrame48K;
        FrameCount++;
    }

    /// <summary>Handles a CPU write to port 0xFE (any port with bit 0 reset).</summary>
    public void WritePortFe(byte value)
    {
        BorderColor = (byte)(value & 0x07);
        MicOut = (value & 0x08) != 0;
        EarOut = (value & 0x10) != 0;
    }

    /// <summary>Handles a CPU read from port 0xFE (keyboard bits 0–4 unpressed, bits 5 &amp; 7 high, bit 6 EAR).</summary>
    public byte ReadPortFe(bool earIn = false) =>
        (byte)(0b1011_1111 | (earIn ? 0x40 : 0x00));
}

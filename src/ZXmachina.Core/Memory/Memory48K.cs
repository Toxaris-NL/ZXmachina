using System.Runtime.CompilerServices;

namespace ZXmachina.Core.Memory;

/// <summary>
/// Banking-ready 48K Spectrum memory map: 4 × 16K page slots
/// (slot 0 = 16K ROM read-only, slots 1–3 = 48K RAM).
/// </summary>
public sealed class Memory48K
{
    /// <summary>Expected size of a 48K ROM image in bytes.</summary>
    public const int RomSize = 16_384;

    private readonly byte[] _rom = new byte[RomSize];
    private readonly byte[] _ramBank5 = new byte[16_384]; // 0x4000-0x7FFF (includes screen RAM)
    private readonly byte[] _ramBank2 = new byte[16_384]; // 0x8000-0xBFFF
    private readonly byte[] _ramBank0 = new byte[16_384]; // 0xC000-0xFFFF

    private readonly byte[][] _slots = new byte[4][];
    private readonly bool[] _writable = [false, true, true, true];

    public Memory48K()
    {
        _slots[0] = _rom;
        _slots[1] = _ramBank5;
        _slots[2] = _ramBank2;
        _slots[3] = _ramBank0;
    }

    /// <summary>Direct read-only view of the screen RAM page (0x4000-0x7FFF) for video rendering.</summary>
    public ReadOnlySpan<byte> ScreenPage => _ramBank5;

    /// <summary>Loads a 16,384-byte ROM image into slot 0.</summary>
    public void LoadRom(ReadOnlySpan<byte> romData, string? romName = null)
    {
        if (romData.Length != RomSize)
        {
            string label = string.IsNullOrWhiteSpace(romName) ? "<rom>" : romName;
            throw new ArgumentException(
                $"ROM '{label}' has size {romData.Length} bytes; expected {RomSize} bytes.",
                nameof(romData));
        }

        romData.CopyTo(_rom);
    }

    /// <summary>Clears all 48K RAM banks to zero (preserving ROM).</summary>
    public void ClearRam()
    {
        Array.Clear(_ramBank5);
        Array.Clear(_ramBank2);
        Array.Clear(_ramBank0);
    }

    /// <summary>CPU memory read.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Read(ushort address) => _slots[address >> 14][address & 0x3FFF];

    /// <summary>CPU memory write (ignored on read-only ROM slot).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(ushort address, byte value)
    {
        int slot = address >> 14;
        if (_writable[slot])
        {
            _slots[slot][address & 0x3FFF] = value;
        }
    }

    /// <summary>Debugger peek (identical to read, never advances T-states).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Peek(ushort address) => _slots[address >> 14][address & 0x3FFF];

    /// <summary>
    /// Debugger poke. Returns false without modifying memory when targeting a read-only slot
    /// unless <paramref name="romWritable"/> is true.
    /// </summary>
    public bool Poke(ushort address, byte value, bool romWritable = false)
    {
        int slot = address >> 14;
        if (!_writable[slot] && !romWritable)
        {
            return false;
        }

        _slots[slot][address & 0x3FFF] = value;
        return true;
    }
}

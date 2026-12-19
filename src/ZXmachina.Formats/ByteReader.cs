using System.Buffers.Binary;

namespace ZXmachina.Formats;

/// <summary>Bounds-checked little-endian reader used by all parsers. Throws <see cref="ZxFormatException"/> on overrun.</summary>
public ref struct ByteReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _pos;

    public ByteReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _pos = 0;
    }

    public readonly int Position => _pos;

    public readonly int Remaining => _data.Length - _pos;

    public ReadOnlySpan<byte> Bytes(int count, string what)
    {
        if (count < 0 || count > Remaining)
        {
            throw new ZxFormatException(FormatErrorKind.Truncated, what);
        }

        var slice = _data.Slice(_pos, count);
        _pos += count;
        return slice;
    }

    public byte U8(string what) => Bytes(1, what)[0];

    public ushort U16(string what) => BinaryPrimitives.ReadUInt16LittleEndian(Bytes(2, what));

    public int U24(string what)
    {
        var b = Bytes(3, what);
        return b[0] | (b[1] << 8) | (b[2] << 16);
    }

    public uint U32(string what) => BinaryPrimitives.ReadUInt32LittleEndian(Bytes(4, what));
}

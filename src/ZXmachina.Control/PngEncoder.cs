using System.Buffers.Binary;
using System.IO.Compression;

namespace ZXmachina.Control;

/// <summary>
/// Deterministic 32-bit RGBA PNG encoder using <see cref="ZLibStream"/> (no external image package required for M2).
/// </summary>
public static class PngEncoder
{
    private static readonly byte[] s_signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] s_crcTable = BuildCrcTable();

    /// <summary>Encodes an <c>0xAARRGGBB</c> framebuffer into PNG bytes.</summary>
    public static byte[] Encode(ReadOnlySpan<uint> argbPixels, int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Image dimensions must be positive.");
        }

        if (argbPixels.Length != width * height)
        {
            throw new ArgumentException("Pixel buffer length does not match width * height.", nameof(argbPixels));
        }

        using var ms = new MemoryStream();
        ms.Write(s_signature);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[0..4], width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], height);
        ihdr[8] = 8;  // Bit depth
        ihdr[9] = 6;  // Color type: RGBA
        ihdr[10] = 0; // Compression method
        ihdr[11] = 0; // Filter method
        ihdr[12] = 0; // Interlace method
        WriteChunk(ms, "IHDR"u8, ihdr);

        byte[] compressed;
        using (var idatStream = new MemoryStream())
        {
            using (var zlib = new ZLibStream(idatStream, CompressionLevel.Optimal, leaveOpen: true))
            {
                int rowStride = 1 + (width * 4);
                byte[] row = new byte[rowStride];
                for (int y = 0; y < height; y++)
                {
                    row[0] = 0; // Filter type 0 (None)
                    int rowBase = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        uint p = argbPixels[rowBase + x];
                        int dst = 1 + (x * 4);
                        row[dst] = (byte)(p >> 16);     // R
                        row[dst + 1] = (byte)(p >> 8);  // G
                        row[dst + 2] = (byte)p;         // B
                        row[dst + 3] = (byte)(p >> 24); // A
                    }

                    zlib.Write(row);
                }
            }

            compressed = idatStream.ToArray();
        }

        WriteChunk(ms, "IDAT"u8, compressed);
        WriteChunk(ms, "IEND"u8, []);
        return ms.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
        output.Write(lenBuf);
        output.Write(type);
        output.Write(data);

        uint crc = 0xFFFF_FFFFu;
        crc = UpdateCrc(crc, type);
        crc = UpdateCrc(crc, data);
        crc ^= 0xFFFF_FFFFu;

        Span<byte> crcBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
        output.Write(crcBuf);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data)
        {
            crc = s_crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB8_8320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}

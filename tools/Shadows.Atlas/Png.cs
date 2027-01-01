using System.Buffers.Binary;
using System.IO.Compression;
using System.IO.Hashing;

namespace Shadows.Atlas;

/// <summary>The smallest thing that writes a picture file.</summary>
internal sealed class Picture(int width, int height)
{
    private readonly byte[] _rgb = new byte[width * height * 3];

    public void Set(int x, int y, (byte R, byte G, byte B) c)
    {
        var at = (y * width + x) * 3;
        (_rgb[at], _rgb[at + 1], _rgb[at + 2]) = c;
    }

    public void Save(string path)
    {
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true))
            for (var y = 0; y < height; y++)
            {
                z.WriteByte(0);
                z.Write(_rgb, y * width * 3, width * 3);
            }
        using var file = File.Create(path);
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), height);
        (head[8], head[9]) = (8, 2);
        Chunk(file, "IHDR"u8, head);
        Chunk(file, "IDAT"u8, raw.ToArray());
        Chunk(file, "IEND"u8, []);
    }

    private static void Chunk(Stream file, ReadOnlySpan<byte> name, ReadOnlySpan<byte> body)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(four, body.Length);
        file.Write(four);
        file.Write(name);
        file.Write(body);
        var crc = new Crc32();
        crc.Append(name);
        crc.Append(body);
        BinaryPrimitives.WriteUInt32BigEndian(four, crc.GetCurrentHashAsUInt32());
        file.Write(four);
    }
}

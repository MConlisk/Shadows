using System.IO.Compression;
using StbImageSharp;

namespace Shadows.Art;

/// <summary>One pixel.</summary>
internal readonly record struct Dot(byte R, byte G, byte B, byte A = 255)
{
    public static Dot Grey(double light, byte alpha = 255) => new(Byte(light), Byte(light), Byte(light), alpha);

    /// <summary>How light it looks, 0 to 1.</summary>
    public double Light => (0.299 * R + 0.587 * G + 0.114 * B) / 255;

    public bool IsClear => A < 128;

    /// <summary>How far apart two colours are.</summary>
    public int From(Dot other) => Math.Abs(R - other.R) + Math.Abs(G - other.G) + Math.Abs(B - other.B);

    public static byte Byte(double share) => (byte)Math.Clamp((int)Math.Round(share * 255), 0, 255);
}

/// <summary>A picture that can be cut up, looked into and put together again.</summary>
internal sealed class Ink(int wide, int tall)
{
    private readonly Dot[] _dots = new Dot[wide * tall];

    public int Wide => wide;
    public int Tall => tall;

    /// <summary>Clear all round.</summary>
    public Dot this[int x, int y]
    {
        get => x < 0 || y < 0 || x >= wide || y >= tall ? default : _dots[y * wide + x];
        set
        {
            if (x >= 0 && y >= 0 && x < wide && y < tall) _dots[y * wide + x] = value;
        }
    }

    public static Ink Read(byte[] file)
    {
        var image = ImageResult.FromMemory(file, ColorComponents.RedGreenBlueAlpha);
        var ink = new Ink(image.Width, image.Height);
        for (var n = 0; n < ink._dots.Length; n++) ink._dots[n] = new(image.Data[4 * n], image.Data[4 * n + 1], image.Data[4 * n + 2], image.Data[4 * n + 3]);
        return ink;
    }

    public static Ink Paint(int wide, int tall, Func<int, int, Dot> at)
    {
        var ink = new Ink(wide, tall);
        for (var y = 0; y < tall; y++) for (var x = 0; x < wide; x++) ink[x, y] = at(x, y);
        return ink;
    }

    public Ink Cut(int x, int y, int across, int down) => Paint(across, down, (cx, cy) => this[x + cx, y + cy]);

    public Ink Map(Func<Dot, Dot> to) => Paint(wide, tall, (x, y) => this[x, y].A == 0 ? default : to(this[x, y]));

    /// <summary>A quarter of the way round, over to its left.</summary>
    public Ink Quarter() => Paint(tall, wide, (x, y) => this[wide - 1 - y, x]);

    public Ink Turned() => Paint(wide, tall, (x, y) => this[wide - 1 - x, y]);

    public void Put(Ink other, int x, int y)
    {
        for (var cy = 0; cy < other.Tall; cy++) for (var cx = 0; cx < other.Wide; cx++) if (other[cx, cy].A > 0) this[x + cx, y + cy] = other[cx, cy];
    }

    /// <summary>The smallest box with everything in it.</summary>
    public (int X, int Y, int Wide, int Tall) Bounds()
    {
        var (left, top, right, bottom) = (wide, tall, -1, -1);
        for (var y = 0; y < tall; y++)
            for (var x = 0; x < wide; x++)
                if (this[x, y].A > 0) (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
        return right < 0 ? default : (left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>As a PNG file.</summary>
    public byte[] ToPng()
    {
        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk("IHDR", [.. Big(wide), .. Big(tall), 8, 6, 0, 0, 0]);
        using (var packed = new MemoryStream())
        {
            using (var zip = new ZLibStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                var row = new byte[wide * 4 + 1];
                for (var y = 0; y < tall; y++)
                {
                    for (var x = 0; x < wide; x++) (row[4 * x + 1], row[4 * x + 2], row[4 * x + 3], row[4 * x + 4]) = (this[x, y].R, this[x, y].G, this[x, y].B, this[x, y].A);
                    zip.Write(row);
                }
            }
            Chunk("IDAT", packed.ToArray());
        }
        Chunk("IEND", []);
        return file.ToArray();

        void Chunk(string kind, byte[] body)
        {
            byte[] whole = [.. kind.Select(c => (byte)c), .. body];
            file.Write(Big(body.Length));
            file.Write(whole);
            file.Write(Big((int)Check(whole)));
        }

        static byte[] Big(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

        static uint Check(byte[] of)
        {
            var sum = 0xFFFFFFFFu;
            foreach (var one in of)
            {
                sum ^= one;
                for (var bit = 0; bit < 8; bit++) sum = (sum & 1) != 0 ? sum >> 1 ^ 0xEDB88320u : sum >> 1;
            }
            return ~sum;
        }
    }
}

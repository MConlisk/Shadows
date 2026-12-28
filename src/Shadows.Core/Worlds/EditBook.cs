using System.Buffers.Binary;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Every square anyone has changed. Land itself is never saved, because it can always be made again; only the
/// differences are. An untouched dimension costs nothing, which is the only way to have 281 trillion of them.
/// </summary>
public sealed class EditBook
{
    private readonly Dictionary<DimensionId, Dictionary<(int X, int Row), Tile>> _pages = [];

    public IReadOnlyCollection<DimensionId> Touched => _pages.Keys;

    public int CountIn(DimensionId id) => _pages.TryGetValue(id, out var page) ? page.Count : 0;

    public void Record(DimensionId id, int x, int row, Tile tile)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Column.Height);
        if (!_pages.TryGetValue(id, out var page)) _pages[id] = page = [];
        page[(Land.Around(x), row)] = tile;
    }

    /// <summary>Puts back everything that was changed in one freshly made column.</summary>
    internal void Restore(Column column)
    {
        if (!_pages.TryGetValue(column.Dimension, out var page)) return;
        // A dimension's page is small next to a lookup per row until someone builds a city, and then rows win.
        if (page.Count < Column.Height)
        {
            foreach (var ((x, row), tile) in page) if (x == column.X) column.Set(row, tile);
            return;
        }
        for (var row = 0; row < Column.Height; row++) if (page.TryGetValue((column.X, row), out var tile)) column.Set(row, tile);
    }

    private const int HeaderSize = 12;
    private const int EntrySize = 5;
    private const uint Mark = 0x57444853; // "SHDW"

    /// <summary>One dimension's changes as bytes, for a file or a network message.</summary>
    public byte[] Pack(DimensionId id)
    {
        var page = _pages.TryGetValue(id, out var found) ? found : [];
        var bytes = new byte[HeaderSize + page.Count * EntrySize];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, Mark);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], Land.Version);
        BinaryPrimitives.WriteInt32LittleEndian(span[8..], page.Count);
        var at = HeaderSize;
        foreach (var ((x, row), tile) in page.OrderBy(e => e.Key))
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span[at..], (ushort)x);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(at + 2)..], (ushort)row);
            span[at + 4] = (byte)tile;
            at += EntrySize;
        }
        return bytes;
    }

    /// <summary>Reads what <see cref="Pack"/> wrote. Returns false, and changes nothing, if the bytes aren't sound.</summary>
    public bool TryUnpack(DimensionId id, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Mark) return false;
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != Land.Version) return false;
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        if (count < 0 || bytes.Length - HeaderSize != (long)count * EntrySize) return false;

        var page = new Dictionary<(int, int), Tile>(count);
        for (var at = HeaderSize; at < bytes.Length; at += EntrySize)
        {
            var x = BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);
            var row = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(at + 2)..]);
            var tile = (Tile)bytes[at + 4];
            if (x >= Land.Width || row >= Column.Height || !Enum.IsDefined(tile)) return false;
            page[(x, row)] = tile;
        }
        _pages[id] = page;
        return true;
    }
}

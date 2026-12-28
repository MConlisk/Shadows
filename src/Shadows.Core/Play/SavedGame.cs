using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>A world and one player in it, as bytes. Land is left out: it is remade from its combination.</summary>
public static class SavedGame
{
    private const uint Mark = 0x32574853; // "SHW2"
    /// <summary>Saves from before claims were a stone. They claimed a whole dimension, so there is no spot to put one on.</summary>
    private const uint MarkBeforeStones = 0x31574853; // "SHW1"
    private const int Most = 1 << 24;

    public sealed record Loaded(ulong Seed, EditBook Edits, ClaimBook Claims, Lands Lands, Journey Journey);

    public static void Write(Stream to, ulong seed, EditBook edits, ClaimBook claims, Journey journey)
    {
        using var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Mark);
        w.Write(Land.Version);
        w.Write(seed);
        w.Write(claims.All.Count);
        foreach (var claim in claims.All)
        {
            w.Write(claim.Holder);
            w.Write(claim.Dimension.Code);
            w.Write(claim.X);
            w.Write(claim.Row);
            w.Write(claim.West);
            w.Write(claim.East);
        }
        w.Write(claims.Grown.Count);
        foreach (var (player, reach) in claims.Grown)
        {
            w.Write(player);
            w.Write(reach);
        }
        w.Write(edits.Touched.Count);
        foreach (var id in edits.Touched)
        {
            var page = edits.Pack(id);
            w.Write(id.Code);
            w.Write(page.Length);
            w.Write(page);
        }
        w.Write(journey.Name);
        w.Write(journey.Here.Code);
        w.Write(journey.Body.X);
        w.Write(journey.Body.Feet);
        w.Write(journey.Pack.Counts.Count);
        foreach (var (tile, count) in journey.Pack.Counts)
        {
            w.Write((byte)tile);
            w.Write(count);
        }
    }

    /// <summary>Reads a save. Throws <see cref="InvalidDataException"/>, and nothing else, if it can't be trusted.</summary>
    public static Loaded Read(Stream from)
    {
        try
        {
            using var r = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
            var mark = r.ReadUInt32();
            Demand(mark is Mark or MarkBeforeStones, "This isn't a Shadows save.");
            Demand(r.ReadInt32() == Land.Version, "This save was made on land from a different version of the game.");
            var seed = r.ReadUInt64();

            var claims = new ClaimBook();
            if (mark == Mark) ReadClaims(r, claims);
            else
            {
                // Their stones go back to their hands, to be set down where they choose.
                for (var n = Count(r); n > 0; n--) (_, _) = (Id(r), r.ReadString());
            }

            var edits = new EditBook();
            for (var n = Count(r); n > 0; n--)
            {
                var id = Id(r);
                Demand(edits.TryUnpack(id, r.ReadBytes(Count(r))), "The changes to a dimension are damaged.");
            }

            var (name, here, x, feet) = (r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
            Demand(!string.IsNullOrWhiteSpace(name), "The player has no name.");
            Demand(Math.Abs(x) < 1e9 && feet is > -10_000 and < Column.Height, "The player is nowhere.");
            var pack = new Pack();
            for (var n = Count(r); n > 0; n--)
            {
                var (tile, count) = ((Tile)r.ReadByte(), r.ReadInt32());
                Demand(Enum.IsDefined(tile) && count > 0, "The pack is damaged.");
                pack.Add(tile, count);
            }
            var lands = new Lands(new Land(seed), edits, claims);
            return new Loaded(seed, edits, claims, lands, new Journey(name, lands, claims, here, x, feet, pack));
        }
        catch (Exception e) when (e is EndOfStreamException or ArgumentException or FormatException or IOException)
        {
            throw new InvalidDataException("The save ends early or is damaged.", e);
        }
    }

    private static void ReadClaims(BinaryReader r, ClaimBook claims)
    {
        for (var n = Count(r); n > 0; n--)
        {
            var claim = new Claim(r.ReadString(), Id(r), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            Demand(claims.Restore(claim), "Two claims conflict.");
        }
        for (var n = Count(r); n > 0; n--) Demand(claims.RestoreReach(r.ReadString(), r.ReadInt32()), "A player's reach is damaged.");
    }

    private static int Count(BinaryReader r)
    {
        var n = r.ReadInt32();
        Demand(n is >= 0 and <= Most, "The save is damaged.");
        return n;
    }

    private static DimensionId Id(BinaryReader r)
    {
        var code = r.ReadUInt64();
        Demand(code < DimensionId.Count, "The save names a dimension that can't exist.");
        return new DimensionId(code);
    }

    private static void Demand(bool sound, string otherwise)
    {
        if (!sound) throw new InvalidDataException(otherwise);
    }
}

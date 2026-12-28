using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>A realm and everyone who has ever been in it, as bytes. Land is left out: it is remade from its combination.</summary>
public static class SavedRealm
{
    private const uint Mark = 0x34574853; // "SHW4"
    /// <summary>From before there were modes, or anything to carry but squares of land.</summary>
    private const uint MarkBeforeCraft = 0x33574853; // "SHW3"
    /// <summary>From before a realm could hold more than one player.</summary>
    private const uint MarkAlone = 0x32574853; // "SHW2"
    /// <summary>From before claims were a stone. They claimed a whole dimension, so there is no spot to put one on.</summary>
    private const uint MarkBeforeStones = 0x31574853; // "SHW1"
    private const int Most = 1 << 24;

    public static void Write(Stream to, Realm realm)
    {
        ArgumentNullException.ThrowIfNull(realm);
        using var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Mark);
        w.Write(Land.Version);
        w.Write(realm.Seed);
        w.Write((byte)realm.Mode);
        w.Write(realm.Claims.All.Count);
        foreach (var claim in realm.Claims.All)
        {
            w.Write(claim.Holder);
            w.Write(claim.Dimension.Code);
            w.Write(claim.X);
            w.Write(claim.Row);
            w.Write(claim.West);
            w.Write(claim.East);
        }
        w.Write(realm.Claims.Grown.Count);
        foreach (var (player, reach) in realm.Claims.Grown)
        {
            w.Write(player);
            w.Write(reach);
        }
        w.Write(realm.Edits.Touched.Count);
        foreach (var id in realm.Edits.Touched)
        {
            var page = realm.Edits.Pack(id);
            w.Write(id.Code);
            w.Write(page.Length);
            w.Write(page);
        }
        var everybody = realm.Everybody().ToArray();
        w.Write(everybody.Length);
        foreach (var r in everybody)
        {
            w.Write(r.Key);
            w.Write(r.Name);
            w.Write(r.Here.Code);
            w.Write(r.X);
            w.Write(r.Feet);
            w.Write(r.Health);
            WritePack(w, r.Pack);
            WriteQuests(w, r.Finished, r.Quests);
        }
        w.Write(realm.Bundles.Count);
        foreach (var bundle in realm.Bundles)
        {
            w.Write(bundle.Whose);
            w.Write(bundle.Dimension.Code);
            w.Write(bundle.X);
            w.Write(bundle.Feet);
            WritePack(w, bundle.Holds);
        }
    }

    /// <summary>Reads a save. Throws <see cref="InvalidDataException"/>, and nothing else, if it can't be trusted.</summary>
    public static Realm Read(Stream from, int roomy = Lands.Roomy)
    {
        try
        {
            using var r = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
            var mark = r.ReadUInt32();
            Demand(mark is Mark or MarkBeforeCraft or MarkAlone or MarkBeforeStones, "This isn't a Shadows save.");
            Demand(r.ReadInt32() == Land.Version, "This save was made on land from a different version of the game.");
            var seed = r.ReadUInt64();
            var mode = mark == Mark ? (Mode)r.ReadByte() : Mode.Normal;
            Demand(Enum.IsDefined(mode), "The save is damaged.");
            var shared = mark is Mark or MarkBeforeCraft;

            var claims = new ClaimBook();
            if (mark != MarkBeforeStones) ReadClaims(r, claims);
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

            var realm = new Realm(seed, edits, claims, roomy, mode: mode);
            for (var n = shared ? Count(r) : 1; n > 0; n--)
            {
                var key = shared ? r.ReadString() : Realm.Unkeyed;
                var (name, here, x, feet) = (r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
                Demand(IsSomewhere(x, feet), "A player is nowhere.");
                var health = shared ? r.ReadDouble() : Journey.FullHealth;
                Demand(health is > 0 and <= Journey.FullHealth, "A player's health is damaged.");
                var pack = ReadPack(r, small: mark != Mark);
                var (finished, quests) = shared ? ReadQuests(r) : (0, []);
                Demand(realm.Recall(new Remembered(key, name, here, x, feet, health, pack, finished, quests)), "Two players conflict.");
            }
            for (var n = mark == Mark ? Count(r) : 0; n > 0; n--)
            {
                var (whose, id, x, feet) = (r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
                Demand(IsSomewhere(x, feet), "Something dropped is nowhere.");
                realm.Leave(whose, id, x, feet, ReadPack(r));
            }
            return realm;
        }
        catch (Exception e) when (e is EndOfStreamException or ArgumentException or FormatException or IOException)
        {
            throw new InvalidDataException("The save ends early or is damaged.", e);
        }
    }

    internal static void WritePack(BinaryWriter w, IReadOnlyCollection<(Item Item, int Count)> pack)
    {
        w.Write(pack.Count);
        foreach (var (item, count) in pack)
        {
            w.Write(item.Code);
            w.Write(count);
        }
    }

    /// <param name="small">Items were one byte each, in saves from when all of them were tiles.</param>
    internal static List<(Item Item, int Count)> ReadPack(BinaryReader r, bool small = false)
    {
        var (pack, seen) = (new List<(Item Item, int Count)>(), new HashSet<Item>());
        for (var n = Count(r); n > 0; n--)
        {
            Demand(Item.TryRead(small ? r.ReadByte() : r.ReadUInt16(), out var item), "A pack is damaged.");
            var count = r.ReadInt32();
            Demand(count > 0 && seen.Add(item), "A pack is damaged.");
            pack.Add((item, count));
        }
        return pack;
    }

    private static bool IsSomewhere(double x, double feet) => Math.Abs(x) < 1e9 && feet is > -10_000 and <= Column.Height;

    internal static void WriteQuests(BinaryWriter w, int finished, IReadOnlyCollection<(Quest Quest, int Slain)> quests)
    {
        w.Write(finished);
        w.Write(quests.Count);
        foreach (var (quest, slain) in quests)
        {
            w.Write(quest.Beast is { } kind ? (byte)(kind + 1) : (byte)0);
            w.Write((byte)quest.Tile);
            w.Write(quest.Count);
            w.Write(quest.Far);
            w.Write(quest.Land);
            w.Write(quest.Lamps);
            w.Write(slain);
        }
    }

    internal static (int Finished, List<(Quest Quest, int Slain)> Quests) ReadQuests(BinaryReader r)
    {
        var finished = r.ReadInt32();
        var quests = new List<(Quest, int)>();
        for (var n = Count(r); n > 0; n--)
        {
            var beast = r.ReadByte();
            quests.Add((new Quest(beast == 0 ? null : (BeastKind)(beast - 1), (Tile)r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()), r.ReadInt32()));
        }
        Demand(new QuestLog().Restore(finished, quests), "A player's quests are damaged.");
        return (finished, quests);
    }

    internal static Claim ReadClaim(BinaryReader r) => new(r.ReadString(), Id(r), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

    internal static DimensionId Id(BinaryReader r)
    {
        var code = r.ReadUInt64();
        Demand(code < DimensionId.Count, "The save names a dimension that can't exist.");
        return new DimensionId(code);
    }

    private static void ReadClaims(BinaryReader r, ClaimBook claims)
    {
        for (var n = Count(r); n > 0; n--) Demand(claims.Restore(ReadClaim(r)), "Two claims conflict.");
        for (var n = Count(r); n > 0; n--) Demand(claims.RestoreReach(r.ReadString(), r.ReadInt32()), "A player's reach is damaged.");
    }

    private static int Count(BinaryReader r)
    {
        var n = r.ReadInt32();
        Demand(n is >= 0 and <= Most, "The save is damaged.");
        return n;
    }

    private static void Demand(bool sound, string otherwise)
    {
        if (!sound) throw new InvalidDataException(otherwise);
    }
}

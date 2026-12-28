using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>A realm and everyone who has ever been in it, as bytes. Land is left out: it is remade from its combination.</summary>
public static class SavedRealm
{
    /// <summary>"SHW", and after it a digit for the version. After the ninth come whatever characters follow.</summary>
    private const uint Mark = 0x574853;
    private const int Version = 12;
    /// <summary>The version that first had each of these. Before stones a claim was a whole dimension, with no spot to put one on.</summary>
    private const int Stones = 2, ManyPlayers = 3, Modes = 4, Chests = 5, Characters = 6, Appearances = 7, Teams = 8, Machines = 9, Belts = 10, Stores = 11, Worlds = 12;
    /// <summary>What a job done before there was anything to learn from it counts for now.</summary>
    private const int OldJob = 50;
    private const int Most = 1 << 24;

    public static void Write(Stream to, Realm realm)
    {
        ArgumentNullException.ThrowIfNull(realm);
        using var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Mark | (uint)('0' + Version) << 24);
        w.Write(Land.Version);
        w.Write(realm.Seed);
        w.Write((byte)realm.Mode);
        w.Write(realm.Claims.Strongholds.Count());
        foreach (var land in realm.Claims.Strongholds) WriteStronghold(w, land);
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
        // One on its way along a track is kept as if it had stopped at the last square it passed.
        w.Write(realm.Lands.Machines.All.Count);
        foreach (var machine in realm.Lands.Machines.All) WriteMachine(w, machine, machine.RunsOnTrack ? machine.Motion.Stopped : machine.Motion);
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
            WriteCharacter(w, r.Character);
            WriteBelt(w, r.Belt ?? Belt.Empty);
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
        foreach (var ((number, off), chest) in realm.Chests.Riding)
            if (realm.Lands.Machines[number] is { } machine) chest.Follow(machine.SquareOf(off, realm.Lands.LayoutOf(machine.Dimension)));
        var chests = realm.Chests.Filled.ToArray();
        w.Write(chests.Length);
        foreach (var chest in chests) WriteChest(w, chest);
        w.Write(realm.Claims.Teams.All.Count());
        foreach (var team in realm.Claims.Teams.All)
        {
            w.Write(team.Count);
            foreach (var player in team) w.Write(player);
        }
        w.Write(realm.World);
    }

    /// <summary>Reads a save. Throws <see cref="InvalidDataException"/>, and nothing else, if it can't be trusted.</summary>
    public static Realm Read(Stream from, int roomy = Lands.Roomy)
    {
        try
        {
            using var r = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
            var mark = r.ReadUInt32();
            var version = (int)(mark >> 24) - '0';
            Demand((mark & 0xFFFFFF) == Mark && version is > 0 and <= 'Z' - '0', "This isn't a Shadows save.");
            Demand(version <= Version, "This save was made by a newer version of the game.");
            Demand(r.ReadInt32() == Land.Version, "This save was made on land from a different version of the game.");
            var seed = r.ReadUInt64();
            var mode = version >= Modes ? (Mode)r.ReadByte() : Mode.Normal;
            Demand(Enum.IsDefined(mode), "The save is damaged.");
            var shared = version >= ManyPlayers;

            var claims = new ClaimBook();
            if (version >= Stones) ReadClaims(r, claims, version >= Teams);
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
            var filled = new HashSet<(DimensionId, Spot)>();
            for (var n = version >= Machines ? Count(r) : 0; n > 0; n--)
            {
                var kept = ReadMachine(r, realm.Lands.Machines.NextNumber);
                var layout = realm.Lands.LayoutOf(kept.Dimension);
                Demand(layout.PartAt(kept.Motion.At.X, kept.Motion.At.Row) == Machine.PartFor(kept.Kind), "Something that moves has nothing to hang from.");
                Demand((kept.IsSettled || !kept.RunsOnTrack) && kept.Pieces.Keys.All(p => kept.SquareOf(p, layout) is { Row: > 0 and < Column.Height } at && (!kept.IsShown || filled.Add((kept.Dimension, Track.Folded(at))))), "Two things that move are in one place.");
                realm.Lands.Put(kept);
            }
            for (var n = shared ? Count(r) : 1; n > 0; n--)
            {
                var key = shared ? r.ReadString() : Realm.Unkeyed;
                var (name, here, x, feet) = (r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
                Demand(IsSomewhere(x, feet), "A player is nowhere.");
                var health = shared ? r.ReadDouble() : Character.UsualHealth;
                var pack = ReadPack(r, small: version < Modes);
                var (finished, quests) = shared ? ReadQuests(r) : (0, []);
                var state = version >= Characters ? ReadCharacter(r, version >= Appearances) : new CharacterState(CharacterClass.None, OldJob * Math.Min(finished, Character.ExperienceFor(Character.TopLevel) / OldJob));
                if (version < Appearances) state = state with { Looks = Looks.Of(name) };
                var character = new Character();
                Demand(character.TryRestore(state) && health > 0 && health <= character.FullHealth, "A player's health is damaged.");
                var belt = version >= Belts ? ReadBelt(r) : Belt.Empty;
                Demand(realm.Recall(new Remembered(key, name, here, x, feet, health, pack, finished, quests, state, belt)), "Two players conflict.");
            }
            for (var n = version >= Modes ? Count(r) : 0; n > 0; n--)
            {
                var (whose, id, x, feet) = (r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
                Demand(IsSomewhere(x, feet), "Something dropped is nowhere.");
                realm.Leave(whose, id, x, feet, ReadPack(r));
            }
            for (var n = version >= Chests ? Count(r) : 0; n > 0; n--)
            {
                var chest = ReadChest(r, version >= Stores);
                // A burner or a grinder is on the wall, and something that moves can have come to rest in front of it.
                if (chest.Kind is StoreKind.Chest or StoreKind.Cart && !chest.IsDouble && realm.Lands.CarriedAt(chest.Dimension, new Spot(chest.X, chest.Row)) is var (machine, off))
                {
                    var rides = chest.Kind switch { StoreKind.Chest => machine.Pieces[off] == Tile.Chest, _ => machine.Kind == MachineKind.Cart && off == Machine.First };
                    Demand(rides && realm.Chests.Restore(chest, machine.Number, off), "There is no chest where one was filled.");
                    continue;
                }
                var stands = chest.Kind switch
                {
                    StoreKind.Burner => edits.FittingAt(chest.Dimension, chest.X, chest.Row).Part == Part.Burner,
                    StoreKind.Grinder => edits.FittingAt(chest.Dimension, chest.X, chest.Row).Part == Part.Grinder,
                    StoreKind.Cart => false,
                    _ when chest.IsDouble => edits.At(chest.Dimension, chest.X, chest.Row) == Tile.ChestWest && edits.At(chest.Dimension, chest.X + 1, chest.Row) == Tile.ChestEast,
                    _ => edits.At(chest.Dimension, chest.X, chest.Row) == Tile.Chest,
                };
                Demand(stands && realm.Chests.Restore(chest), "There is no chest where one was filled.");
            }
            for (var n = version >= Teams ? Count(r) : 0; n > 0; n--)
            {
                var team = new List<string>();
                for (var m = Count(r); m > 0 && team.Count <= TeamBook.Most; m--) team.Add(r.ReadString());
                Demand(claims.Teams.Restore(team), "A team is damaged.");
            }
            Demand(claims.Strongholds.All(l => l.Claims.All(c => claims.Teams.AreTogether(c.Holder, l.Claims[0].Holder))), "A stronghold is held by people who aren't together.");
            // An older one is given its own from here on.
            if (version >= Worlds) realm.World = r.ReadUInt64();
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

    internal static void WriteCharacter(BinaryWriter w, CharacterState character)
    {
        w.Write((byte)character.Class);
        w.Write(character.Experience);
        foreach (var kind in Character.Attributes) w.Write((byte)character[kind]);
        w.Write(character.Looks.Code);
    }

    /// <param name="hasLooks">Saves from before people could choose how they look don't say.</param>
    internal static CharacterState ReadCharacter(BinaryReader r, bool hasLooks = true)
    {
        var state = new CharacterState((CharacterClass)r.ReadByte(), r.ReadInt32());
        foreach (var kind in Character.Attributes) state = state.With(kind, r.ReadByte());
        if (hasLooks) state = state with { Looks = ReadLooks(r) };
        Demand(new Character().TryRestore(state), "Nobody could be that.");
        return state;
    }

    internal static void WriteBelt(BinaryWriter w, Belt belt)
    {
        foreach (var item in belt.List) w.Write(item.Code);
    }

    internal static Belt ReadBelt(BinaryReader r)
    {
        var places = new Item[Belt.Places];
        for (var n = 0; n < places.Length; n++) Demand(Item.TryRead(r.ReadUInt16(), out places[n]), "A belt is damaged.");
        return Belt.From(places) ?? throw new InvalidDataException("Nobody could arrange a belt like that.");
    }

    internal static Looks ReadLooks(BinaryReader r) => Looks.TryRead(r.ReadUInt64(), out var looks) ? looks : throw new InvalidDataException("Nobody could look like that.");

    internal static void WriteChest(BinaryWriter w, Chest chest)
    {
        w.Write(chest.Dimension.Code);
        w.Write(chest.X);
        w.Write(chest.Row);
        w.Write(chest.IsDouble);
        w.Write((byte)chest.Kind);
        WritePack(w, chest.List);
    }

    /// <param name="hasKind">Before there were burners and grinders there was nothing but chests, and nothing was said about it.</param>
    internal static Chest ReadChest(BinaryReader r, bool hasKind = true)
    {
        var (id, x, row, isDouble, kind) = (Id(r), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), hasKind ? (StoreKind)r.ReadByte() : StoreKind.Chest);
        return Chest.From(id, x, row, isDouble, ReadPack(r), kind) ?? throw new InvalidDataException("No chest could hold that.");
    }

    internal static void WriteMachine(BinaryWriter w, Machine machine, Motion motion)
    {
        w.Write((byte)machine.Kind);
        w.Write(machine.Dimension.Code);
        w.Write(machine.IsUpright);
        WriteMotion(w, motion);
        w.Write((byte)machine.Pieces.Count);
        foreach (var ((dx, dy), tile) in machine.Pieces)
        {
            w.Write((sbyte)dx);
            w.Write((sbyte)dy);
            w.Write((byte)tile);
        }
    }

    internal static Machine ReadMachine(BinaryReader r, int number)
    {
        var (kind, id, isUpright, motion) = ((MachineKind)r.ReadByte(), Id(r), r.ReadBoolean(), ReadMotion(r));
        var pieces = new ((int, int), Tile)[r.ReadByte()];
        for (var n = 0; n < pieces.Length; n++) pieces[n] = ((r.ReadSByte(), r.ReadSByte()), (Tile)r.ReadByte());
        return Machine.From(number, kind, id, isUpright, motion, pieces) ?? throw new InvalidDataException("Nothing that moves is built like that.");
    }

    internal static void WriteMotion(BinaryWriter w, Motion motion)
    {
        w.Write((ushort)motion.At.X);
        w.Write((ushort)motion.At.Row);
        w.Write((byte)((motion.Way > 0 ? 1 : 0) | (motion.IsTurned ? 2 : 0) | (motion.IsSettled ? 4 : 0) | (motion.Goal is null ? 0 : 8)));
        // At rest there is no more to say.
        if (motion.IsSettled) return;
        w.Write(motion.Progress);
        w.Write(motion.Speed);
        if (motion.Goal is not { } goal) return;
        w.Write((ushort)goal.X);
        w.Write((ushort)goal.Row);
    }

    internal static Motion ReadMotion(BinaryReader r)
    {
        var (at, flags) = (new Spot(r.ReadUInt16(), r.ReadUInt16()), r.ReadByte());
        var motion = new Motion(at) { Way = (flags & 1) != 0 ? 1 : -1, IsTurned = (flags & 2) != 0 };
        motion = (flags & 4) != 0 ? motion.Stopped
            : motion with { IsSettled = false, Progress = r.ReadDouble(), Speed = r.ReadDouble(), Goal = (flags & 8) != 0 ? new Spot(r.ReadUInt16(), r.ReadUInt16()) : null };
        Demand(flags < 16 && motion.IsSound, "Nothing could move like that.");
        return motion;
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

    internal static void WriteStronghold(BinaryWriter w, Stronghold land)
    {
        w.Write((byte)land.Claims.Count);
        foreach (var claim in land.Claims)
        {
            w.Write(claim.Holder);
            w.Write(claim.Dimension.Code);
            w.Write(claim.X);
            w.Write(claim.Row);
            w.Write(claim.West);
            w.Write(claim.East);
        }
    }

    /// <param name="isShared">Before there were teams every stone stood alone, and nothing was said about how many there were.</param>
    internal static Stronghold ReadStronghold(BinaryReader r, bool isShared = true)
    {
        var claims = new Claim[isShared ? Math.Min((int)r.ReadByte(), TeamBook.Most + 1) : 1];
        for (var n = 0; n < claims.Length; n++) claims[n] = new(r.ReadString(), Id(r), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        return Stronghold.From(claims) ?? throw new InvalidDataException("Nobody could hold that land.");
    }

    internal static DimensionId Id(BinaryReader r)
    {
        var code = r.ReadUInt64();
        Demand(code < DimensionId.Count, "The save names a dimension that can't exist.");
        return new DimensionId(code);
    }

    private static void ReadClaims(BinaryReader r, ClaimBook claims, bool areShared)
    {
        for (var n = Count(r); n > 0; n--) Demand(claims.Restore(ReadStronghold(r, areShared)), "Two claims conflict.");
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

using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>A realm and everyone who has ever been in it, as bytes. Land is left out: it is remade from its combination.</summary>
public static class SavedRealm
{
    /// <summary>"SHW". The byte after it is the version.</summary>
    private const uint Mark = 0x574853;
    /// <summary>Goes up whenever what a save holds changes. No other version is read: see rule 1 in CLAUDE.md.</summary>
    private const uint Version = 72;
    private const int Most = 1 << 24;

    public static void Write(Stream to, Realm realm)
    {
        ArgumentNullException.ThrowIfNull(realm);
        using var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Mark | Version << 24);
        w.Write(Land.Version);
        w.Write(realm.Seed);
        w.Write((byte)realm.Mode);
        w.Write(realm.Played);
        WriteRounds(w, realm.Rounds);
        w.Write(realm.Sealed.All.Count);
        foreach (var (number, on) in realm.Sealed.All) WriteSealed(w, number, on);
        w.Write(realm.Policies.All.Count);
        foreach (var (number, plan) in realm.Policies.All) WritePolicy(w, number, plan);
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
        // And one that ran on a building in decay is kept with that building's state.
        foreach (var state in realm.Edits.Touched.SelectMany(realm.Edits.StatesIn))
        {
            w.Write(state.Shape.Machines.Count);
            foreach (var machine in state.Shape.Machines) WriteMachine(w, machine, machine.Motion);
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
            WriteCharacter(w, r.Character);
            WriteBelt(w, r.Belt ?? Belt.Empty);
            WriteCards(w, r.Cards ?? []);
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
        var darkness = realm.DarknessKept;
        WriteBlight(w, darkness.Blight);
        w.Write(darkness.Health);
        var vendors = realm.Wanderers.State;
        w.Write(vendors.Visits);
        w.Write(vendors.Looks);
        w.Write(vendors.Passing);
        w.Write(vendors.Here.Count);
        foreach (var vendor in vendors.Here)
        {
            w.Write((byte)vendor.Kind);
            w.Write(vendor.Visit);
            w.Write(vendor.Dimension.Code);
            w.Write(vendor.At.X);
            w.Write(vendor.At.Row);
            w.Write(vendor.Stays);
            w.Write((byte)vendor.Left.Count);
            foreach (var left in vendor.Left) w.Write((byte)left);
        }
        var insured = realm.Insurers.State;
        w.Write(insured.Requests.Count);
        foreach (var request in insured.Requests) WriteRequest(w, request);
        var sites = realm.Lands.Sites;
        WriteSites(w, sites.Fallen);
        WriteSites(w, sites.Running);
        w.Write(sites.Slain.Count);
        foreach (var ((id, first), posts) in sites.Slain)
        {
            w.Write(id.Code);
            w.Write((ushort)first);
            w.Write(posts);
        }
        w.Write(sites.Found.Count);
        foreach (var (id, at) in sites.Found)
        {
            w.Write(id.Code);
            w.Write((ushort)at.X);
            w.Write((ushort)at.Row);
        }
        // Whoever is out raiding when a world is shut goes home, and there is no more to it.
        var due = realm.Outlaws.State;
        w.Write(due.Count);
        foreach (var (holder, left) in due)
        {
            w.Write(holder);
            w.Write(left);
        }
    }

    /// <summary>Reads a save. Throws <see cref="InvalidDataException"/>, and nothing else, if it can't be trusted.</summary>
    public static Realm Read(Stream from, int roomy = Lands.Roomy)
    {
        try
        {
            using var r = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
            var mark = r.ReadUInt32();
            Demand((mark & 0xFFFFFF) == Mark, "This isn't a Shadows save.");
            Demand(mark >> 24 == Version, "This save was made by a different version of the game.");
            Demand(r.ReadInt32() == Land.Version, "This save was made on land from a different version of the game.");
            var seed = r.ReadUInt64();
            var mode = (Mode)r.ReadByte();
            Demand(Enum.IsDefined(mode), "The save is damaged.");
            var played = r.ReadDouble();
            var rounds = ReadRounds(r);
            Demand(played is >= 0 and < 1e12, "The save is damaged.");
            var cards = new List<(int Number, SealedCard On)>();
            for (var n = Count(r); n > 0; n--) cards.Add(ReadSealed(r));
            var plans = new List<(int Number, Policy On)>();
            for (var n = Count(r); n > 0; n--) plans.Add(ReadPolicy(r));

            var claims = new ClaimBook();
            for (var n = Count(r); n > 0; n--) Demand(claims.Restore(ReadStronghold(r)), "Two claims conflict.");
            for (var n = Count(r); n > 0; n--) Demand(claims.RestoreReach(r.ReadString(), r.ReadInt32()), "A player's reach is damaged.");

            var (edits, touched) = (new EditBook(), new List<DimensionId>());
            for (var n = Count(r); n > 0; n--)
            {
                var id = Id(r);
                touched.Add(id);
                Demand(edits.TryUnpack(id, r.ReadBytes(Count(r))), "The changes to a dimension are damaged.");
            }

            var realm = new Realm(seed, edits, claims, roomy, mode: mode, played: played) { Rounds = rounds };
            foreach (var (number, on) in cards) Demand(realm.Sealed.Restore(number, on), "A sealed card is damaged.");
            foreach (var (number, plan) in plans) Demand(realm.Policies.Restore(number, plan), "An insurance policy is damaged.");
            void Check(IEnumerable<(Item Item, int Count)> holds) => Demand(holds.All(h => (h.Item.AsSealed is null || realm.Sealed[h.Item] is not null) && (h.Item.AsPolicy is null || realm.Policies[h.Item] is not null)), "There is nothing on a card.");
            var filled = new HashSet<(DimensionId, Spot)>();
            for (var n = Count(r); n > 0; n--)
            {
                var kept = ReadMachine(r, realm.Lands.Machines.NextNumber);
                var layout = realm.Lands.LayoutOf(kept.Dimension);
                Demand(layout.PartAt(kept.Motion.At.X, kept.Motion.At.Row) == Machine.PartFor(kept.Kind), "Something that moves has nothing to hang from.");
                Demand((kept.IsSettled || !kept.RunsOnTrack) && kept.Pieces.Keys.All(p => kept.SquareOf(p, layout) is { Row: > 0 and < Column.Height } at && (!kept.IsShown || filled.Add((kept.Dimension, Track.Folded(at))))), "Two things that move are in one place.");
                realm.Lands.Put(kept);
            }
            foreach (var id in touched)
                foreach (var state in edits.StatesIn(id))
                {
                    var ran = new Machine[Math.Min(Count(r), state.Shape.Fittings.Count + 1)];
                    for (var n = 0; n < ran.Length; n++) ran[n] = ReadMachine(r, 0);
                    Demand(ran.Length <= state.Shape.Fittings.Count && Array.TrueForAll(ran, m => m.Dimension == id && (m.IsSettled || !m.RunsOnTrack) && state.Shape.Fittings.Any(f => f.At == m.Motion.At && f.Fitting.Part == Machine.PartFor(m.Kind))),
                        "Something that moved had nothing to hang from.");
                    state.Shape.Machines = ran;
                }
            for (var n = Count(r); n > 0; n--)
            {
                var (key, name, here, x, feet) = (r.ReadString(), r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
                Demand(IsSomewhere(x, feet), "A player is nowhere.");
                var (health, pack) = (r.ReadDouble(), ReadPack(r));
                Check(pack);
                var (finished, quests) = ReadQuests(r);
                var state = ReadCharacter(r);
                var character = new Character();
                Demand(character.TryRestore(state) && health > 0 && health <= character.FullHealth, "A player's health is damaged.");
                Demand(realm.Recall(new Remembered(key, name, here, x, feet, health, pack, finished, quests, state, ReadBelt(r), ReadCards(r))), "Two players conflict.");
            }
            for (var n = Count(r); n > 0; n--)
            {
                var (whose, id, x, feet) = (r.ReadString(), Id(r), r.ReadDouble(), r.ReadDouble());
                Demand(IsSomewhere(x, feet), "Something dropped is nowhere.");
                var holds = ReadPack(r);
                Check(holds);
                realm.Leave(whose, id, x, feet, holds);
            }
            for (var n = Count(r); n > 0; n--)
            {
                var chest = ReadChest(r);
                Check(chest.List);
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
                    _ => (edits.At(chest.Dimension, chest.X, chest.Row) ?? realm.Lands.Sites.TileAt(chest.Dimension, new Spot(chest.X, chest.Row))) == Tile.Chest,
                };
                Demand(stands && realm.Chests.Restore(chest), "There is no chest where one was filled.");
            }
            for (var n = Count(r); n > 0; n--)
            {
                var team = new List<string>();
                for (var m = Count(r); m > 0 && team.Count <= TeamBook.Most; m--) team.Add(r.ReadString());
                Demand(claims.Teams.Restore(team), "A team is damaged.");
            }
            Demand(claims.Strongholds.All(l => l.Claims.All(c => claims.Teams.AreTogether(c.Holder, l.Claims[0].Holder))), "A stronghold is held by people who aren't together.");
            realm.World = r.ReadUInt64();
            var darkness = new DarknessState(ReadBlight(r), r.ReadDouble());
            Demand(darkness.IsSound, "The darkness is damaged.");
            realm.DarknessKept = darkness;
            var (visits, looks, passing) = (r.ReadInt32(), r.ReadInt32(), r.ReadDouble());
            var wandering = new List<VendorState>();
            for (var n = Count(r); n > 0; n--)
                wandering.Add(new((VendorKind)r.ReadByte(), r.ReadInt32(), Id(r), new Spot(r.ReadInt32(), r.ReadInt32()), r.ReadDouble(), [.. r.ReadBytes(r.ReadByte()).Select(b => (int)b)]));
            var vendors = new VendorsState(visits, looks, passing, wandering);
            Demand(realm.Wanderers.IsSound(vendors), "Somebody who wanders is lost.");
            realm.Wanderers.State = vendors;
            var requests = new List<InsuranceRequest>();
            for (var n = Count(r); n > 0; n--) requests.Add(ReadRequest(r));
            var insured = new InsurersState(requests);
            Demand(Insurers.IsSound(insured), "An insurance is damaged.");
            realm.Insurers.State = insured;
            var sites = realm.Lands.Sites;
            foreach (var key in ReadSites(r)) Demand(sites.Fall(key), "A hold that fell was never there.");
            foreach (var key in ReadSites(r)) Demand(sites.Start(key), "There is no mine where one was found.");
            for (var n = Count(r); n > 0; n--) Demand(sites.Slay((Id(r), r.ReadUInt16()), r.ReadUInt64()), "Somebody died who never lived.");
            for (var n = Count(r); n > 0; n--) Demand(sites.Find(Id(r), new Spot(r.ReadUInt16(), r.ReadUInt16())), "There was never a chest where one was found.");
            var due = new List<RaidDue>();
            for (var n = Count(r); n > 0; n--) due.Add(new(r.ReadString(), r.ReadDouble()));
            Demand(Bandits.IsSound(due), "Nobody could be raided then.");
            realm.Outlaws.State = due;
            return realm;
        }
        catch (Exception e) when (e is EndOfStreamException or ArgumentException or FormatException or IOException)
        {
            throw new InvalidDataException("The save ends early or is damaged.", e);
        }
    }

    internal static void WriteRounds(BinaryWriter w, Rounds rounds)
    {
        w.Write(rounds.Beaten);
        w.Write(rounds.Taken);
        w.Write((byte)rounds.Last);
        w.Write(rounds.By ?? "");
    }

    internal static Rounds ReadRounds(BinaryReader r)
    {
        var rounds = new Rounds(r.ReadInt32(), r.ReadInt32(), (Outcome)r.ReadByte(), r.ReadString());
        Demand(rounds.IsSound, "The rounds of the darkness are damaged.");
        return rounds;
    }

    internal static void WriteBlight(BinaryWriter w, BlightState blight)
    {
        w.Write(blight.Reach);
        w.Write(blight.Peak);
        w.Write(blight.IsEbbing);
        w.Write(blight.IsWaste);
    }

    internal static BlightState ReadBlight(BinaryReader r)
    {
        var blight = new BlightState(r.ReadDouble(), r.ReadDouble(), r.ReadBoolean(), r.ReadBoolean());
        Demand(blight.IsSound, "The corruption is damaged.");
        return blight;
    }

    internal static void WriteSites(BinaryWriter w, IReadOnlyCollection<(DimensionId Id, int First)> sites)
    {
        w.Write(sites.Count);
        foreach (var (id, first) in sites)
        {
            w.Write(id.Code);
            w.Write((ushort)first);
        }
    }

    internal static List<(DimensionId Id, int First)> ReadSites(BinaryReader r)
    {
        var sites = new List<(DimensionId, int)>();
        for (var n = Count(r); n > 0; n--) sites.Add((Id(r), r.ReadUInt16()));
        return sites;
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

    internal static List<(Item Item, int Count)> ReadPack(BinaryReader r)
    {
        var (pack, seen) = (new List<(Item Item, int Count)>(), new HashSet<Item>());
        for (var n = Count(r); n > 0; n--)
        {
            Demand(Item.TryRead(r.ReadUInt16(), out var item), "A pack is damaged.");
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

    internal static CharacterState ReadCharacter(BinaryReader r)
    {
        var state = new CharacterState((CharacterClass)r.ReadByte(), r.ReadInt32());
        foreach (var kind in Character.Attributes) state = state.With(kind, r.ReadByte());
        state = state with { Looks = ReadLooks(r) };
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

    internal static void WriteSealed(BinaryWriter w, int number, SealedCard on)
    {
        w.Write((ushort)number);
        WriteCards(w, [on.Card]);
        w.Write(on.Maker);
    }

    internal static (int Number, SealedCard On) ReadSealed(BinaryReader r)
    {
        var number = r.ReadUInt16();
        var cards = ReadCards(r);
        Demand(cards.Length == 1, "There is nothing on a sealed card.");
        return (number, new(cards[0], r.ReadString()));
    }

    internal static void WritePolicy(BinaryWriter w, int number, Policy policy)
    {
        w.Write((ushort)number);
        w.Write(policy.Holder);
        w.Write(policy.Dimension.Code);
        w.Write((ushort)policy.At.X);
        w.Write((ushort)policy.At.Row);
        WriteShape(w, policy.Shape);
    }

    internal static (int Number, Policy On) ReadPolicy(BinaryReader r)
    {
        var number = r.ReadUInt16();
        var (holder, dimension) = (r.ReadString(), Id(r));
        var at = new Spot(r.ReadUInt16(), r.ReadUInt16());
        var policy = new Policy(holder, dimension, at, ReadShape(r));
        Demand(number < PolicyBook.Most && PolicyBook.IsSound(policy), "An insurance policy is damaged.");
        return (number, policy);
    }

    internal static void WriteShape(BinaryWriter w, BuildingShape shape)
    {
        w.Write(shape.Squares.Count);
        foreach (var (at, tile) in shape.Squares)
        {
            w.Write((ushort)at.X);
            w.Write((ushort)at.Row);
            w.Write((byte)tile);
        }
        w.Write(shape.Fittings.Count);
        foreach (var (at, fitting) in shape.Fittings)
        {
            w.Write((ushort)at.X);
            w.Write((ushort)at.Row);
            w.Write(fitting.Code);
        }
        w.Write(shape.Machines.Count);
        foreach (var machine in shape.Machines) WriteMachine(w, machine, machine.Motion);
    }

    internal static BuildingShape ReadShape(BinaryReader r)
    {
        var squares = new List<(Spot, Tile)>();
        for (var n = Count(r); n > 0; n--)
        {
            var (x, row, tile) = ((int)r.ReadUInt16(), (int)r.ReadUInt16(), (Tile)r.ReadByte());
            Demand(x < Land.Width && row < Column.Height && Enum.IsDefined(tile), "A building plan is damaged.");
            squares.Add((new Spot(x, row), tile));
        }
        var fittings = new List<(Spot, Fitting)>();
        for (var n = Count(r); n > 0; n--)
        {
            var (x, row, code) = ((int)r.ReadUInt16(), (int)r.ReadUInt16(), r.ReadByte());
            var fitting = new Fitting(code);
            Demand(x < Land.Width && row < Column.Height && fitting.IsSound, "A building plan is damaged.");
            fittings.Add((new Spot(x, row), fitting));
        }
        var machines = new List<Machine>();
        for (var n = Count(r); n > 0; n--) machines.Add(ReadMachine(r, 0));
        var shape = new BuildingShape(squares, fittings, machines);
        Demand(shape.IsSound, "A building plan is damaged.");
        return shape;
    }

    private static void WriteRequest(BinaryWriter w, InsuranceRequest request)
    {
        w.Write(request.Player);
        w.Write((byte)request.Stage);
        w.Write(request.Dimension.Code);
        w.Write((ushort)request.At.X);
        w.Write((ushort)request.At.Row);
        w.Write((ushort)request.Stand.X);
        w.Write((ushort)request.Stand.Row);
        w.Write(request.Visit);
        w.Write(request.Shape is not null);
        if (request.Shape is { } shape) WriteShape(w, shape);
    }

    private static InsuranceRequest ReadRequest(BinaryReader r)
    {
        var player = r.ReadString();
        var stage = (InsuranceStage)r.ReadByte();
        var dimension = Id(r);
        var at = new Spot(r.ReadUInt16(), r.ReadUInt16());
        var stand = new Spot(r.ReadUInt16(), r.ReadUInt16());
        var visit = r.ReadInt32();
        var shape = r.ReadBoolean() ? ReadShape(r) : null;
        return new(player, stage, dimension, at, stand, visit, shape);
    }

    internal static void WriteCards(BinaryWriter w, IReadOnlyList<Card> cards)
    {
        w.Write((byte)cards.Count);
        foreach (var (id, x, row) in cards)
        {
            w.Write(id.Code);
            w.Write((ushort)x);
            w.Write((ushort)row);
        }
    }

    internal static Card[] ReadCards(BinaryReader r)
    {
        var cards = new Card[Math.Min((int)r.ReadByte(), Deck.Most)];
        for (var n = 0; n < cards.Length; n++) cards[n] = new(Id(r), r.ReadUInt16(), r.ReadUInt16());
        Demand(cards.Length < Deck.Most && Array.TrueForAll(cards, c => c.IsSound), "A deck of cards is damaged.");
        return cards;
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

    internal static Chest ReadChest(BinaryReader r)
    {
        var (id, x, row, isDouble, kind) = (Id(r), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), (StoreKind)r.ReadByte());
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

    internal static Stronghold ReadStronghold(BinaryReader r)
    {
        var claims = new Claim[Math.Min((int)r.ReadByte(), TeamBook.Most + 1)];
        for (var n = 0; n < claims.Length; n++) claims[n] = new(r.ReadString(), Id(r), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        return Stronghold.From(claims) ?? throw new InvalidDataException("Nobody could hold that land.");
    }

    internal static DimensionId Id(BinaryReader r)
    {
        var code = r.ReadUInt64();
        Demand(code < DimensionId.Count, "The save names a dimension that can't exist.");
        return new DimensionId(code);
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

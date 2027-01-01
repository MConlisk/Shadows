using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net;

/// <summary>Something a guest says to the host.</summary>
public abstract record Ask
{
    /// <summary>Who I am, what I'm called here, and proof of both that and the password.</summary>
    public sealed record Enter(int Protocol, string Name, byte[] PublicKey, byte[] Signature, byte[] Password) : Ask;
    /// <summary>What I wanted, tick by tick, counted from the first.</summary>
    public sealed record Act(uint First, IReadOnlyList<Intent> Wants) : Ask;
    public sealed record Talk(Trade To) : Ask;
    public sealed record Take(Trade From, int Which) : Ask;
    public sealed record GiveUp(int Which) : Ask;
    public sealed record Say(string Words) : Ask;
    /// <param name="Which">Its place in <see cref="Craft.All"/>.</param>
    public sealed record Make(int Which) : Ask;
    public sealed record Upgrade(Station Station) : Ask;
    /// <summary>Get me off this land.</summary>
    public sealed record ShowOut : Ask;
    /// <summary>Let me see in this chest, until I say <see cref="Shut"/> or walk off.</summary>
    public sealed record Open(Spot At) : Ask;
    public sealed record Shut : Ask;
    /// <summary>Put so many of these in the chest I have open, or as many as I have and it can take.</summary>
    public sealed record PutIn(Item Item, int Count) : Ask;
    public sealed record TakeOut(Item Item, int Count) : Ask;
    /// <summary>This is what I am. It can be said once.</summary>
    public sealed record Choose(CharacterClass Class) : Ask;
    /// <summary>Put one of my points into this.</summary>
    public sealed record Raise(AttributeKind Kind) : Ask;
    public sealed record Drop(Item Item, int Count) : Ask;
    /// <summary>Pick up whatever is lying beside me.</summary>
    public sealed record PickUp : Ask;
    /// <summary>This is how I look from now on.</summary>
    public sealed record Dress(Looks Looks) : Ask;
    /// <summary>I would like to be in a team with them. If they have asked me already, then we are.</summary>
    public sealed record TeamUp(string With) : Ask;
    /// <summary>Take them out of my team. It may be me.</summary>
    public sealed record PartWith(string Who) : Ask;
    /// <summary>Press this button, or have this detector look for something else.</summary>
    public sealed record Work(Spot At) : Ask;
    /// <summary>Keep this for me: it is how I have what I use arranged.</summary>
    public sealed record Arrange(Belt Belt) : Ask;
    /// <summary>Make a card of where I am.</summary>
    public sealed record Snap : Ask;
    /// <summary>Throw this one of my cards away.</summary>
    public sealed record Discard(int Which) : Ask;
    /// <summary>I am talking to this vendor, or to none any more.</summary>
    public sealed record Hail(int? Visit) : Ask;
    /// <summary>I'll take this one of the deals they offer.</summary>
    public sealed record Barter(int Which) : Ask;
    /// <summary>Have a copy of this one of my cards sealed, by the cryptographer I am talking to.</summary>
    public sealed record Seal(int Which) : Ask;
    /// <summary>Put this sealed card in my deck.</summary>
    public sealed record Unseal(Item Item) : Ask;
    /// <summary>Put this thing on my land right again. It is known by its first square.</summary>
    public sealed record Mend(Spot At) : Ask;
    /// <summary>Pay the insurance salesman here and take the card for what was appraised.</summary>
    public sealed record Insure : Ask;
}

/// <summary>Something the host says to a guest.</summary>
public abstract record Tell
{
    public sealed record Hello(int Protocol, int Land, byte[] Nonce, bool Password) : Tell;
    /// <summary>You can't come in, or you have to go.</summary>
    public sealed record Refused(string Why) : Tell;
    /// <param name="World">Which world this is, for whoever remembers what they saw in it.</param>
    /// <param name="Beat">Ticks between one <see cref="Moment"/> and the next.</param>
    public sealed record Welcome(ulong Seed, ulong World, Mode Mode, string Name, int Beat) : Tell;
    /// <summary>Everything ever changed in one dimension.</summary>
    public sealed record Page(DimensionId Id, byte[] Changes) : Tell;
    /// <summary>You have left this dimension so far behind that you won't be told about it any more.</summary>
    public sealed record Forget(DimensionId Id) : Tell;
    public sealed record Edit(DimensionId Id, int X, int Row, Tile Tile) : Tell;
    /// <summary>What is on the wall of one square now.</summary>
    public sealed record Fit(DimensionId Id, int X, int Row, Fitting Fitting) : Tell;
    /// <summary>Things that can move, all of each, as they are now.</summary>
    public sealed record MachinesAre(IReadOnlyList<Machine> Machines) : Tell;
    /// <summary>The last of it has been taken down.</summary>
    public sealed record MachineGone(int Number) : Tell;
    /// <summary>A stronghold, as it is now. Whatever else you knew of its holders' claims is over.</summary>
    public sealed record LandIs(Stronghold Land) : Tell;
    /// <summary>Someone's stone no longer stands, and what it added is wild. Any stones beside it hold what they held.</summary>
    public sealed record ClaimGone(string Holder) : Tell;
    /// <summary>Everyone in your team, and everyone else who is here.</summary>
    public sealed record CompanyIs(IReadOnlyList<Person> People) : Tell;
    /// <summary>How things stood after the host had done everything you wanted up to a tick.</summary>
    /// <param name="Heart">The heart of the darkness, if it is near enough to be seen.</param>
    /// <param name="Moving">Where everything nearby is that has moved since the last of these, by its number.</param>
    /// <param name="Flights">Everything nearby that is in the air.</param>
    /// <param name="Snares">Every trap nearby that is at anything.</param>
    public sealed record Moment(uint Upto, BodyState Body, CurtainState Curtain, float Health, float Fallen, Heart? Heart, IReadOnlyList<(int Number, Motion Motion)> Moving, IReadOnlyList<Sighting> Others, IReadOnlyList<Flight> Flights, IReadOnlyList<Snare> Snares) : Tell;
    public sealed record CharacterIs(CharacterState Character) : Tell;
    /// <summary>How you had what you use arranged when you were last here. It is said once, before you are told what you carry.</summary>
    public sealed record BeltIs(Belt Belt) : Tell;
    /// <summary>Every card you have made. The one of the town goes without saying.</summary>
    public sealed record DeckIs(IReadOnlyList<Card> Taken) : Tell;
    /// <summary>How far the corruption reaches, and how far it did. Which land that is, everyone can work out for themselves.</summary>
    public sealed record BlightIs(BlightState Blight) : Tell;
    /// <summary>These holds have fallen, by the dimension each is in and its first column. Nobody goes raiding from there any more.</summary>
    public sealed record HoldsFell(IReadOnlyCollection<(DimensionId Id, int First)> Holds) : Tell;
    /// <summary>How often the darkness has come, and what came of it.</summary>
    public sealed record RoundsAre(Rounds Rounds) : Tell;
    /// <summary>What the vendor you are talking to has, or null if you are talking to none any more.</summary>
    public sealed record StallIs(Stall? Stall) : Tell;
    /// <summary>What is on a sealed card that you have, or can see in the chest you have open.</summary>
    public sealed record SealedIs(int Number, SealedCard On) : Tell;
    /// <summary>What is on an insurance card that you have, or can see in the chest you have open.</summary>
    public sealed record PolicyIs(int Number, Policy On) : Tell;
    public sealed record PackIs(IReadOnlyCollection<(Item Item, int Count)> Pack) : Tell;
    /// <summary>What is in the chest you have open, or null if you no longer have one open.</summary>
    public sealed record ChestIs(Chest? Chest) : Tell;
    public sealed record QuestsAre(int Finished, IReadOnlyCollection<(Quest Quest, int Slain)> Quests) : Tell;
    public sealed record Told(Notice Notice) : Tell;
    /// <summary>Someone spoke, or with no name, the host did.</summary>
    public sealed record Said(string Who, string Words) : Tell;
}

/// <summary>Messages as bytes. Reading trusts nothing: whatever arrives, it gives a sound message or <see cref="InvalidDataException"/>.</summary>
public static class Wire
{
    /// <summary>Bump this whenever a message changes. Guests and hosts that don't match are told so.</summary>
    public const int Protocol = 21;
    /// <summary>The most ticks a guest may send at once.</summary>
    public const int MostWants = 32;
    public const int LongestSaying = 200;
    /// <summary>The most people, beasts or machines a host may tell of in one message. A guest takes any more for a mistake, and leaves.</summary>
    public const int MostAtOnce = 2000;
    /// <summary>Where a beast's kind would be, for something nobody is any more, and for the first kind of vendor.</summary>
    private const byte Bundle = 255, FirstVendor = 224;

    /// <summary>What someone wants after a trip over the wire, so their own computer works with exactly what the host will.</summary>
    public static Intent AsSent(Intent want) => want with { Walk = MathF.Round(Math.Clamp(want.Walk, -1, 1) * 127) / 127 };

    public static byte[] Write(Ask ask) => Write(w =>
    {
        switch (ask)
        {
            case Ask.Enter m: w.Write((byte)1); w.Write(m.Protocol); w.Write(m.Name); Bytes(w, m.PublicKey); Bytes(w, m.Signature); Bytes(w, m.Password); break;
            case Ask.Act m: w.Write((byte)2); w.Write(m.First); w.Write((byte)m.Wants.Count); foreach (var want in m.Wants) Put(w, want); break;
            case Ask.Talk m: w.Write((byte)3); w.Write((byte)m.To); break;
            case Ask.Take m: w.Write((byte)4); w.Write((byte)m.From); w.Write((byte)m.Which); break;
            case Ask.GiveUp m: w.Write((byte)5); w.Write((byte)m.Which); break;
            case Ask.Say m: w.Write((byte)6); w.Write(m.Words); break;
            case Ask.Make m: w.Write((byte)7); w.Write((ushort)m.Which); break;
            case Ask.Upgrade m: w.Write((byte)8); w.Write((byte)m.Station); break;
            case Ask.ShowOut: w.Write((byte)9); break;
            case Ask.Open m: w.Write((byte)10); w.Write(m.At.X); w.Write(m.At.Row); break;
            case Ask.Shut: w.Write((byte)11); break;
            case Ask.PutIn m: w.Write((byte)12); w.Write(m.Item.Code); w.Write(m.Count); break;
            case Ask.TakeOut m: w.Write((byte)13); w.Write(m.Item.Code); w.Write(m.Count); break;
            case Ask.Choose m: w.Write((byte)14); w.Write((byte)m.Class); break;
            case Ask.Raise m: w.Write((byte)15); w.Write((byte)m.Kind); break;
            case Ask.Drop m: w.Write((byte)16); w.Write(m.Item.Code); w.Write(m.Count); break;
            case Ask.PickUp: w.Write((byte)17); break;
            case Ask.Dress m: w.Write((byte)18); w.Write(m.Looks.Code); break;
            case Ask.TeamUp m: w.Write((byte)19); w.Write(m.With); break;
            case Ask.PartWith m: w.Write((byte)20); w.Write(m.Who); break;
            case Ask.Work m: w.Write((byte)21); w.Write(m.At.X); w.Write(m.At.Row); break;
            case Ask.Arrange m: w.Write((byte)22); SavedRealm.WriteBelt(w, m.Belt); break;
            case Ask.Snap: w.Write((byte)23); break;
            case Ask.Discard m: w.Write((byte)24); w.Write((byte)m.Which); break;
            case Ask.Hail m: w.Write((byte)25); w.Write(m.Visit ?? -1); break;
            case Ask.Barter m: w.Write((byte)26); w.Write((byte)m.Which); break;
            case Ask.Seal m: w.Write((byte)27); w.Write((byte)m.Which); break;
            case Ask.Unseal m: w.Write((byte)28); w.Write(m.Item.Code); break;
            case Ask.Mend m: w.Write((byte)29); w.Write(m.At.X); w.Write(m.At.Row); break;
            case Ask.Insure: w.Write((byte)30); break;
            default: throw new ArgumentOutOfRangeException(nameof(ask));
        }
    });

    public static byte[] Write(Tell tell) => Write(w =>
    {
        switch (tell)
        {
            case Tell.Hello m: w.Write((byte)1); w.Write(m.Protocol); w.Write(m.Land); Bytes(w, m.Nonce); w.Write(m.Password); break;
            case Tell.Refused m: w.Write((byte)2); w.Write(m.Why); break;
            case Tell.Welcome m: w.Write((byte)3); w.Write(m.Seed); w.Write(m.World); w.Write((byte)m.Mode); w.Write(m.Name); w.Write((byte)m.Beat); break;
            case Tell.Page m: w.Write((byte)4); w.Write(m.Id.Code); Bytes(w, m.Changes); break;
            case Tell.Forget m: w.Write((byte)5); w.Write(m.Id.Code); break;
            case Tell.Edit m: w.Write((byte)6); w.Write(m.Id.Code); w.Write((ushort)m.X); w.Write((ushort)m.Row); w.Write((byte)m.Tile); break;
            case Tell.LandIs m: w.Write((byte)7); SavedRealm.WriteStronghold(w, m.Land); break;
            case Tell.ClaimGone m: w.Write((byte)8); w.Write(m.Holder); break;
            case Tell.Moment m: w.Write((byte)9); Put(w, m); break;
            case Tell.PackIs m: w.Write((byte)10); SavedRealm.WritePack(w, m.Pack); break;
            case Tell.QuestsAre m: w.Write((byte)11); SavedRealm.WriteQuests(w, m.Finished, m.Quests); break;
            case Tell.Told m: w.Write((byte)12); w.Write((byte)m.Notice.Kind); w.Write(m.Notice.Who); w.Write(m.Notice.A); w.Write(m.Notice.B); break;
            case Tell.Said m: w.Write((byte)13); w.Write(m.Who); w.Write(m.Words); break;
            case Tell.ChestIs m: w.Write((byte)14); w.Write(m.Chest is not null); if (m.Chest is { } chest) SavedRealm.WriteChest(w, chest); break;
            case Tell.CharacterIs m: w.Write((byte)15); SavedRealm.WriteCharacter(w, m.Character); break;
            case Tell.CompanyIs m: w.Write((byte)16); w.Write((ushort)m.People.Count); foreach (var p in m.People) { w.Write(p.Name); w.Write((byte)p.Bond); w.Write(p.IsHere); w.Write(p.HasTeam); } break;
            case Tell.Fit m: w.Write((byte)17); w.Write(m.Id.Code); w.Write((ushort)m.X); w.Write((ushort)m.Row); w.Write(m.Fitting.Code); break;
            case Tell.MachinesAre m: w.Write((byte)18); w.Write((ushort)m.Machines.Count); foreach (var one in m.Machines) { w.Write(one.Number); SavedRealm.WriteMachine(w, one, one.Motion); } break;
            case Tell.MachineGone m: w.Write((byte)19); w.Write(m.Number); break;
            case Tell.BeltIs m: w.Write((byte)20); SavedRealm.WriteBelt(w, m.Belt); break;
            case Tell.DeckIs m: w.Write((byte)21); SavedRealm.WriteCards(w, m.Taken); break;
            case Tell.BlightIs m: w.Write((byte)22); SavedRealm.WriteBlight(w, m.Blight); break;
            case Tell.RoundsAre m: w.Write((byte)23); SavedRealm.WriteRounds(w, m.Rounds); break;
            case Tell.StallIs m: w.Write((byte)24); w.Write(m.Stall is not null); if (m.Stall is { } stall) Put(w, stall); break;
            case Tell.SealedIs m: w.Write((byte)25); SavedRealm.WriteSealed(w, m.Number, m.On); break;
            case Tell.HoldsFell m: w.Write((byte)26); SavedRealm.WriteSites(w, m.Holds); break;
            case Tell.PolicyIs m: w.Write((byte)27); SavedRealm.WritePolicy(w, m.Number, m.On); break;
            default: throw new ArgumentOutOfRangeException(nameof(tell));
        }
    });

    public static Ask ReadAsk(byte[] message) => Read<Ask>(message, r => r.ReadByte() switch
    {
        1 => new Ask.Enter(r.ReadInt32(), r.ReadString(), Bytes(r), Bytes(r), Bytes(r)),
        2 => new Ask.Act(r.ReadUInt32(), Many(r, r.ReadByte(), MostWants, Want)),
        3 => new Ask.Talk(One<Trade>(r)),
        4 => new Ask.Take(One<Trade>(r), r.ReadByte()),
        5 => new Ask.GiveUp(r.ReadByte()),
        6 => new Ask.Say(r.ReadString()),
        7 => new Ask.Make(r.ReadUInt16()),
        8 => new Ask.Upgrade(One<Station>(r)),
        9 => new Ask.ShowOut(),
        10 => new Ask.Open(Place(r)),
        11 => new Ask.Shut(),
        12 => new Ask.PutIn(Thing(r), r.ReadInt32()),
        13 => new Ask.TakeOut(Thing(r), r.ReadInt32()),
        14 => new Ask.Choose(One<CharacterClass>(r)),
        15 => new Ask.Raise(One<AttributeKind>(r)),
        16 => new Ask.Drop(Thing(r), r.ReadInt32()),
        17 => new Ask.PickUp(),
        18 => new Ask.Dress(SavedRealm.ReadLooks(r)),
        19 => new Ask.TeamUp(r.ReadString()),
        20 => new Ask.PartWith(r.ReadString()),
        21 => new Ask.Work(Place(r)),
        22 => new Ask.Arrange(SavedRealm.ReadBelt(r)),
        23 => new Ask.Snap(),
        24 => new Ask.Discard(r.ReadByte()),
        25 => new Ask.Hail(r.ReadInt32() is >= 0 and var visit ? visit : null),
        26 => new Ask.Barter(r.ReadByte()),
        27 => new Ask.Seal(r.ReadByte()),
        28 => new Ask.Unseal(Thing(r)),
        29 => new Ask.Mend(Place(r)),
        30 => new Ask.Insure(),
        _ => throw new InvalidDataException("Nobody asks that."),
    });

    public static Tell ReadTell(byte[] message) => Read<Tell>(message, r => r.ReadByte() switch
    {
        1 => new Tell.Hello(r.ReadInt32(), r.ReadInt32(), Bytes(r), r.ReadBoolean()),
        2 => new Tell.Refused(r.ReadString()),
        3 => new Tell.Welcome(r.ReadUInt64(), r.ReadUInt64(), One<Mode>(r), r.ReadString(), Math.Clamp((int)r.ReadByte(), 1, 60)),
        4 => new Tell.Page(SavedRealm.Id(r), Bytes(r)),
        5 => new Tell.Forget(SavedRealm.Id(r)),
        6 => new Tell.Edit(SavedRealm.Id(r), Below(r.ReadUInt16(), Land.Width), Below(r.ReadUInt16(), Column.Height), One<Tile>(r)),
        7 => new Tell.LandIs(SavedRealm.ReadStronghold(r)),
        8 => new Tell.ClaimGone(r.ReadString()),
        9 => ReadMoment(r),
        10 => new Tell.PackIs(SavedRealm.ReadPack(r)),
        11 => SavedRealm.ReadQuests(r) is var q ? new Tell.QuestsAre(q.Finished, q.Quests) : null!,
        12 => new Tell.Told(new Notice(One<NoticeKind>(r), r.ReadString(), r.ReadInt32(), r.ReadInt32())),
        13 => new Tell.Said(r.ReadString(), r.ReadString()),
        14 => new Tell.ChestIs(r.ReadBoolean() ? SavedRealm.ReadChest(r) : null),
        15 => new Tell.CharacterIs(SavedRealm.ReadCharacter(r)),
        16 => new Tell.CompanyIs(Many(r, r.ReadUInt16(), MostAtOnce, r => new Person(r.ReadString(), One<Bond>(r), r.ReadBoolean(), r.ReadBoolean()))),
        17 => new Tell.Fit(SavedRealm.Id(r), Below(r.ReadUInt16(), Land.Width), Below(r.ReadUInt16(), Column.Height), Fitted(r)),
        18 => new Tell.MachinesAre(Many(r, r.ReadUInt16(), MostAtOnce, r => SavedRealm.ReadMachine(r, r.ReadInt32()))),
        19 => new Tell.MachineGone(r.ReadInt32()),
        20 => new Tell.BeltIs(SavedRealm.ReadBelt(r)),
        21 => new Tell.DeckIs(SavedRealm.ReadCards(r)),
        22 => new Tell.BlightIs(SavedRealm.ReadBlight(r)),
        23 => new Tell.RoundsAre(SavedRealm.ReadRounds(r)),
        24 => new Tell.StallIs(r.ReadBoolean() ? Stocked(r) : null),
        25 => SavedRealm.ReadSealed(r) is var (number, on) ? new Tell.SealedIs(number, on) : null!,
        26 => new Tell.HoldsFell(SavedRealm.ReadSites(r)),
        27 => SavedRealm.ReadPolicy(r) is var (number, on) ? new Tell.PolicyIs(number, on) : null!,
        _ => throw new InvalidDataException("No host says that."),
    });

    private static void Put(BinaryWriter w, in Intent want)
    {
        var flags = (want.Run ? 1 : 0) | (want.Jump ? 2 : 0) | (want.Turning is null ? 0 : 4) | (want.Dig is null ? 0 : 8) | (want.Place is null ? 0 : 16) | (want.Strike is null ? 0 : 32) | (want.Down ? 64 : 0) | (want.Card is null ? 0 : 128);
        w.Write((byte)flags);
        w.Write((sbyte)MathF.Round(Math.Clamp(want.Walk, -1, 1) * 127));
        w.Write(want.Holding.Code);
        if (want.Turning is { } dial) w.Write((byte)dial);
        if (want.Card is { } card) w.Write((byte)card);
        if (want.Dig is { } dig) { w.Write(dig.X); w.Write(dig.Row); }
        if (want.Place is { } place) { w.Write(place.X); w.Write(place.Row); }
        if (want.Strike is { } strike) { w.Write(strike.X); w.Write(strike.Row); }
    }

    private static Intent Want(BinaryReader r)
    {
        var flags = r.ReadByte();
        var want = new Intent { Run = (flags & 1) != 0, Jump = (flags & 2) != 0, Down = (flags & 64) != 0, Walk = Math.Max(-127, (int)r.ReadSByte()) / 127f, Holding = Thing(r) };
        if ((flags & 4) != 0) want = want with { Turning = Turned(r) };
        if ((flags & 128) != 0) want = want with { Card = r.ReadByte() };
        Spot? Next(int flag) => (flags & flag) == 0 ? null : Place(r);
        return want with { Dig = Next(8), Place = Next(16), Strike = Next(32) };
    }

    private static void Put(BinaryWriter w, Tell.Moment m)
    {
        w.Write(m.Upto);
        w.Write(m.Body.X);
        w.Write(m.Body.Feet);
        w.Write(m.Body.SpeedX);
        w.Write(m.Body.SpeedY);
        w.Write(m.Body.Grounded);
        w.Write((sbyte)m.Body.Facing);
        w.Write(m.Curtain.Centre);
        w.Write((sbyte)m.Curtain.Run);
        w.Write(m.Curtain.Held is not null);
        if (m.Curtain.Held is { } dial) w.Write((byte)dial);
        w.Write(m.Curtain.Toward is not null);
        if (m.Curtain.Toward is { } card) w.Write(card.Code);
        w.Write(m.Curtain.HeldByClaim);
        w.Write(m.Curtain.Heading.Code);
        // Nearly always one or two dimensions, so runs of them are far shorter than a list.
        for (var n = 0; n < Curtain.Span;)
        {
            var (id, length) = (m.Curtain.Stamps[n], 1);
            while (n + length < Curtain.Span && m.Curtain.Stamps[n + length] == id) length++;
            w.Write((byte)length);
            w.Write(id.Code);
            n += length;
        }
        w.Write(m.Health);
        w.Write(m.Fallen);
        w.Write(m.Heart is not null);
        if (m.Heart is { } heart) Put(w, heart);
        w.Write((ushort)m.Moving.Count);
        foreach (var (number, motion) in m.Moving)
        {
            w.Write(number);
            SavedRealm.WriteMotion(w, motion);
        }
        w.Write((ushort)m.Others.Count);
        foreach (var o in m.Others)
        {
            w.Write(o.Id);
            w.Write(o.IsBundle ? Bundle : o.Vendor is { } trade ? (byte)(FirstVendor + trade) : o.Kind is { } kind ? (byte)(kind + 1) : (byte)0);
            if (o.Kind is null) w.Write(o.Name); // People, vendors and bundles.
            w.Write(o.Dimension.Code);
            w.Write((float)Land.Between(0.0, o.X));
            w.Write((float)o.Feet);
            if (o.IsBundle) continue;
            if (o.Vendor is not null)
            {
                w.Write((sbyte)o.Facing);
                w.Write(o.Looks.Code);
                continue;
            }
            w.Write(o.Rides);
            w.Write((sbyte)o.Facing);
            w.Write((byte)(Math.Clamp(o.Health, 0, 1) * 255));
            w.Write((byte)(Math.Clamp(o.Swing, 0, 1) * 255));
            w.Write(o.Grounded);
            if (o.Kind is not null)
            {
                w.Write(o.IsCorrupted);
                continue;
            }
            w.Write(o.Outfit.Held.Code);
            w.Write(o.Outfit.IsHoldingCard);
            w.Write(o.Outfit.Helm is { } helm ? (byte)(helm + 1) : (byte)0);
            w.Write(o.Outfit.Mail is { } mail ? (byte)(mail + 1) : (byte)0);
            w.Write(o.Outfit.Boots is { } boots ? (byte)(boots + 1) : (byte)0);
            w.Write(o.Looks.Code);
        }
        w.Write((ushort)m.Flights.Count);
        foreach (var f in m.Flights)
        {
            w.Write(f.Id);
            w.Write((byte)f.Kind);
            w.Write(f.Dimension.Code);
            w.Write((float)Land.Between(0.0, f.X));
            w.Write((float)f.Row);
            w.Write((float)f.SpeedX);
            w.Write((float)f.SpeedY);
        }
        w.Write((ushort)m.Snares.Count);
        foreach (var s in m.Snares)
        {
            w.Write(s.Dimension.Code);
            w.Write((ushort)s.At.X);
            w.Write((ushort)s.At.Row);
            w.Write((byte)s.Phase);
            w.Write((byte)(Math.Clamp(s.Share, 0, 1) * 255));
        }
    }

    private static Tell.Moment ReadMoment(BinaryReader r)
    {
        var upto = r.ReadUInt32();
        var body = new BodyState(Real(r.ReadDouble()), Real(r.ReadDouble()), Real(r.ReadDouble()), Real(r.ReadDouble()), r.ReadBoolean(), r.ReadSByte() < 0 ? -1 : 1);
        var (centre, run, dial) = (Within(r.ReadInt32()), r.ReadSByte(), r.ReadBoolean() ? Turned(r) : (Dial?)null);
        var toward = r.ReadBoolean() ? SavedRealm.Id(r) : (DimensionId?)null;
        if (Math.Abs((int)run) >= Curtain.ColumnsPerClick) throw new InvalidDataException("That curtain doesn't fit.");
        var (held, heading) = (r.ReadBoolean(), SavedRealm.Id(r));
        var stamps = new List<DimensionId>(Curtain.Span);
        while (stamps.Count < Curtain.Span)
        {
            var (length, id) = (r.ReadByte(), SavedRealm.Id(r));
            if (length == 0 || stamps.Count + length > Curtain.Span) throw new InvalidDataException("That curtain doesn't fit.");
            for (var n = 0; n < length; n++) stamps.Add(id);
        }
        var (health, fallen) = ((float)Real(r.ReadSingle()), (float)Real(r.ReadSingle()));
        var heart = r.ReadBoolean() ? Beating(r) : null;
        var moving = Many(r, r.ReadUInt16(), MostAtOnce, r => (r.ReadInt32(), SavedRealm.ReadMotion(r)));
        var others = Many(r, r.ReadUInt16(), MostAtOnce, r =>
        {
            var (id, kind) = (r.ReadInt32(), r.ReadByte());
            var trade = kind is >= FirstVendor and < Bundle ? (VendorKind)(kind - FirstVendor) : (VendorKind?)null;
            if (trade is { } t ? !Enum.IsDefined(t) : kind is > 0 and not Bundle && !Enum.IsDefined((BeastKind)(kind - 1))) throw new InvalidDataException("There is no such beast.");
            var (name, where, x, feet) = (kind == 0 || kind >= FirstVendor ? r.ReadString() : "", SavedRealm.Id(r), Real(r.ReadSingle()), Real(r.ReadSingle()));
            if (kind == Bundle) return new Sighting(id, null, name, where, x, feet, 1) { IsBundle = true };
            if (trade is not null) return new Sighting(id, null, name, where, x, feet, r.ReadSByte() < 0 ? -1 : 1) { Vendor = trade, Looks = SavedRealm.ReadLooks(r), Health = 1, Grounded = true };
            var rides = r.ReadInt32();
            return new Sighting(id, kind == 0 ? null : (BeastKind)(kind - 1), name, where, x, feet, r.ReadSByte() < 0 ? -1 : 1)
            {
                Rides = rides, Health = r.ReadByte() / 255f, Swing = r.ReadByte() / 255f, Grounded = r.ReadBoolean(),
                IsCorrupted = kind != 0 && r.ReadBoolean(), Outfit = kind == 0 ? Dressed(r) : default, Looks = kind == 0 ? SavedRealm.ReadLooks(r) : default,
            };
        });
        var flights = Many(r, r.ReadUInt16(), MostAtOnce, r => new Flight(r.ReadInt32(), One<MissileKind>(r), SavedRealm.Id(r), Real(r.ReadSingle()), Real(r.ReadSingle()), Real(r.ReadSingle()), Real(r.ReadSingle())));
        var snares = Many(r, r.ReadUInt16(), MostAtOnce, r => new Snare(SavedRealm.Id(r), new Spot(Below(r.ReadUInt16(), Land.Width), Below(r.ReadUInt16(), Column.Height)), One<TrapPhase>(r), r.ReadByte() / 255f));
        return new Tell.Moment(upto, body, new CurtainState(centre, run, dial, heading, held, stamps, toward), health, fallen, heart, moving, others, flights, snares);
    }

    private static void Put(BinaryWriter w, Heart heart)
    {
        w.Write((float)heart.X);
        w.Write((float)heart.Row);
        w.Write((byte)heart.Mood);
        w.Write(heart.Health);
        w.Write((byte)heart.Marks.Count);
        foreach (var mark in heart.Marks) w.Write(mark);
    }

    private static Heart Beating(BinaryReader r)
    {
        var (x, row, mood, health) = (Real(r.ReadSingle()), Real(r.ReadSingle()), One<Mood>(r), (float)Real(r.ReadSingle()));
        return new Heart(x, row, mood, Math.Clamp(health, 0, 1), Many(r, r.ReadByte(), Heart.MostMarks, r => Within(r.ReadInt32())));
    }

    private static void Put(BinaryWriter w, Stall stall)
    {
        w.Write(stall.Visit);
        w.Write((byte)stall.Kind);
        w.Write(stall.Name);
        w.Write((byte)Math.Clamp(stall.Stays, 0, 255));
        w.Write((byte)stall.Deals.Count);
        foreach (var (deal, left) in stall.Deals)
        {
            w.Write(deal.Gives.Code);
            w.Write((ushort)deal.Count);
            w.Write(deal.Takes.Code);
            w.Write((ushort)deal.Price);
            w.Write((byte)left);
        }
        w.Write(stall.Fee.What.Code);
        w.Write((ushort)stall.Fee.Count);
    }

    private static Stall Stocked(BinaryReader r) => new(r.ReadInt32(), One<VendorKind>(r), r.ReadString(), r.ReadByte(),
        Many(r, r.ReadByte(), Stall.MostDeals, r => (new Deal(Thing(r), r.ReadUInt16(), Thing(r), r.ReadUInt16()), (int)r.ReadByte())), (Thing(r), r.ReadUInt16()));

    private static Outfit Dressed(BinaryReader r)
    {
        var (held, isHoldingCard) = (Thing(r), r.ReadBoolean());
        return new Outfit(held, Worn(r), Worn(r), Worn(r), isHoldingCard);
    }

    private static byte[] Write(Action<BinaryWriter> write)
    {
        using var to = new MemoryStream();
        using (var w = new BinaryWriter(to)) write(w);
        return to.ToArray();
    }

    private static T Read<T>(byte[] message, Func<BinaryReader, T> read)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(message));
            var result = read(r);
            return r.BaseStream.Position == message.Length ? result : throw new InvalidDataException("There is more here than there should be.");
        }
        catch (Exception e) when (e is EndOfStreamException or ArgumentException or FormatException or IOException)
        {
            throw new InvalidDataException("That message is damaged.", e);
        }
    }

    private static void Bytes(BinaryWriter w, byte[] bytes)
    {
        w.Write(bytes.Length);
        w.Write(bytes);
    }

    private static byte[] Bytes(BinaryReader r)
    {
        var length = r.ReadInt32();
        if (length < 0 || length > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException("That message is damaged.");
        return r.ReadBytes(length);
    }

    private static List<T> Many<T>(BinaryReader r, int count, int most, Func<BinaryReader, T> read)
    {
        if (count > most) throw new InvalidDataException("That is too many at once.");
        var all = new List<T>(count);
        for (var n = 0; n < count; n++) all.Add(read(r));
        return all;
    }

    private static T One<T>(BinaryReader r) where T : struct, Enum
    {
        var value = (T)Enum.ToObject(typeof(T), r.ReadByte());
        return Enum.IsDefined(value) ? value : throw new InvalidDataException($"There is no such {typeof(T).Name}.");
    }

    private static Dial Turned(BinaryReader r) => r.ReadByte() is var dial && dial < DimensionId.Dials ? (Dial)dial : throw new InvalidDataException("Nothing turns like that.");

    private static Spot Place(BinaryReader r) => new(Within(r.ReadInt32()), Within(r.ReadInt32()));

    private static Item Thing(BinaryReader r) => Item.TryRead(r.ReadUInt16(), out var item) ? item : throw new InvalidDataException("There is no such thing.");

    private static Fitting Fitted(BinaryReader r) => new Fitting(r.ReadByte()) is var fitting && (fitting.IsNothing || fitting.IsSound) ? fitting : throw new InvalidDataException("Nothing like that goes on a wall.");

    private static Grade? Worn(BinaryReader r) =>
        r.ReadByte() is var grade && grade == 0 ? null : Enum.IsDefined((Grade)(grade - 1)) ? (Grade)(grade - 1) : throw new InvalidDataException("Nothing is made that way.");

    private static int Below(int value, int limit) => value < limit ? value : throw new InvalidDataException("That is off the edge of the world.");

    /// <summary>Nobody walks this far, and sums with numbers this size can't overflow.</summary>
    private static int Within(int value) => value is > -1_000_000_000 and < 1_000_000_000 ? value : throw new InvalidDataException("That is nowhere.");

    private static double Real(double value) => Math.Abs(value) < 1e9 ? value : throw new InvalidDataException("That is nowhere.");
}

using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Net.Tests;

public class HostTests(ITestOutputHelper output)
{
    /// <summary>Wanders, jumps, turns dials and digs, the same way every time.</summary>
    private static Intent Wander(int n, int seed)
    {
        var random = new Random(seed + n / 25);
        return new Intent
        {
            Walk = random.Next(3) == 0 ? -1 : 1, Run = random.Next(2) == 0, Jump = n % 25 < 12 && random.Next(2) == 0,
            Turning = random.Next(2) == 0 ? (Dial)random.Next(12) : null,
        };
    }

    [Fact]
    public void Playing_on_the_host_itself_only_a_blow_ever_needs_putting_right()
    {
        using var table = new Table();
        var ash = table.SeatOwner("ash");
        table.Run(3);
        var (blows, health) = (0, Character.UsualHealth);
        table.Run(60 * 40, (g, n) =>
        {
            // A blow, or waking up somewhere else after one too many.
            if (g.Journey!.Health < health || g.Journey.Health > health + 1) blows++;
            health = g.Journey.Health;
            Assert.InRange(g.Corrections, 0, blows);
            return Wander(n, 1);
        });
        output.WriteLine($"{ash.Corrections} corrections, {blows} blows");
        Assert.Equal(GuestState.Inside, ash.State);
        table.Run(3);
        Assert.Equal(table["ash"].Journey.Body.X, ash.Journey!.Body.X);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(9, 6)]
    [InlineData(20, 1)]
    public void Over_a_slow_connection_a_guest_moves_at_once_and_ends_up_where_the_host_says(int delay, int jitter)
    {
        var random = new Random(4);
        using var table = new Table();
        var ash = table.Seat("ash", () => delay + random.Next(jitter));
        table.Run(4 * (delay + jitter) + 20);
        Assert.Equal(GuestState.Inside, ash.State);
        var x = ash.Journey!.Body.X;
        table.Run(4, (_, _) => new Intent { Walk = 1 });
        Assert.True(ash.Journey.Body.X > x, "moves before the host has heard of it");

        table.Run(60 * 30, (_, n) => Wander(n, 2));
        var corrections = ash.Corrections;
        table.Run(4 * (delay + jitter) + 60);
        output.WriteLine($"{corrections} corrections in 30 s, {table.ReceivedBy(ash) / 30 / 1024.0:0.0} KB a second");
        Assert.InRange(corrections, 0, 40);
        var (told, truth) = (ash.Journey, table["ash"].Journey);
        Assert.Equal(truth.Body.X, told.Body.X, 3);
        Assert.Equal(truth.Body.Feet, told.Body.Feet, 3);
        Assert.Equal(truth.Curtain.Fingerprint, told.Curtain.Fingerprint);
    }

    /// <summary>What a card does is worked out on their own computer as well, and the two had better agree about every step.</summary>
    [Fact]
    public void Someone_far_away_can_make_a_card_and_walk_with_it_and_nobody_else_hears_of_it()
    {
        using var table = new Table();
        var (ash, birch) = (table.Seat("ash", () => 5), table.Seat("birch", () => 3));
        table.Run(60);
        ash.Snap();
        table.Run(30);
        Assert.Equal((2, 1), (ash.Journey!.Deck.All.Count, birch.Journey!.Deck.All.Count));
        Assert.Equal(table["ash"].Journey.Deck.All, ash.Journey.Deck.All);
        Assert.Equal(Table.Middle, ash.Journey.Deck.Taken[0].Dimension);

        var before = ash.Corrections;
        foreach (var (card, to) in new[] { (0, DimensionId.Top), (1, Table.Middle) })
        {
            for (var n = 0; n < 60 && ash.Journey.Curtain.Heading != to; n++)
                table.Run(60, (g, k) => g != ash ? new Intent() : new Intent { Walk = 1, Run = true, Card = card, Jump = k % 40 < 20 });
            table.Run(60);
            Assert.Equal((to, to), (ash.Journey.Curtain.Heading, table["ash"].Journey.Curtain.Heading));
            Assert.Equal(table["ash"].Journey.Curtain.Fingerprint, ash.Journey.Curtain.Fingerprint);
        }
        Assert.InRange(ash.Corrections - before, 0, 3);
        Assert.Equal(Table.Middle, birch.Journey.Curtain.Heading);
        ash.Discard(1);
        table.Run(30);
        Assert.Single(ash.Journey.Deck.All);
    }

    [Fact]
    public void Everyone_knows_how_far_the_corruption_reaches_and_only_whoever_is_near_sees_the_heart_of_it()
    {
        var realm = new Realm(random: new Random(5));
        realm.Lands.Blight.Reach = 70;
        using var table = new Table(realm);
        var (ash, birch) = (table.Seat("ash", () => 4), table.Seat("birch"));
        table.Run(60);
        Assert.InRange(ash.Lands!.Blight.Reach, 70, 70.1);
        Assert.Null(ash.Heart);
        var body = realm.Here.Single(t => t.Name == "ash").Journey;
        body.Curtain.Jump(DimensionId.Bottom, realm.Lands.Blight.Root + 15);
        body.Body.State = new BodyState(realm.Lands.Blight.Root + 15, 200, 0, 0, false, 1);
        table.Run(400);
        Assert.Null(birch.Heart);
        var (seen, truth) = (ash.Heart!, realm.Heart!);
        Assert.Equal(0, Land.Between(truth.X, seen.X), 1.5);
        Assert.Equal(truth.Row, seen.Row, 1.5);
        // It is hurt, and what that does to the corruption is known at once.
        realm.DarknessKept = realm.DarknessKept with { Blight = realm.Lands.Blight.State with { Reach = 30 } };
        table.Run(20);
        Assert.Equal(realm.Lands.Blight.Reach, ash.Lands.Blight.Reach, 0.002);
        Assert.Equal(realm.Lands.Blight.Reach, birch.Lands!.Blight.Reach, 0.002);
    }

    [Fact]
    public void Everyone_is_told_which_world_they_are_in()
    {
        using var table = new Table();
        var (ash, birch) = (table.SeatOwner("ash"), table.Seat("birch", () => 4));
        table.Run(30);
        Assert.Equal((table.Realm.World, table.Realm.World), (ash.World, birch.World));
        using var other = new Table();
        var cedar = other.Seat("cedar");
        other.Run(10);
        Assert.NotEqual(ash.World, cedar.World);
    }

    [Fact]
    public void Guests_see_each_other_and_what_each_other_builds()
    {
        using var table = new Table();
        var (ash, birch) = (table.Seat("ash", () => 4), table.Seat("birch", () => 6));
        table.Run(60);
        table["ash"].Journey.Pack.Add(Tile.Wood, 3);
        var near = Assert.Single(birch.Others, o => o.Kind is null);
        Assert.Equal("ash", near.Name);
        Assert.Equal(table["ash"].Journey.Body.X, near.X, 1);

        table.Run(20);
        Assert.Equal(3, ash.Journey!.Pack[Tile.Wood]);
        var spot = new Spot(3, ash.Journey.ColumnAt(3).Surface - 1);
        if (!ash.Journey.CanPlace(spot, Tile.Wood)) spot = Enumerable.Range(-5, 11).Select(x => new Spot(x, ash.Journey.ColumnAt(x).Surface - 1)).First(s => ash.Journey.CanPlace(s, Tile.Wood));
        table.Run(1, (g, _) => g == ash ? new Intent { Place = spot, Holding = Tile.Wood } : new Intent());
        table.Run(30);
        Assert.Equal(Tile.Wood, ash.Journey.TileAt(spot.X, spot.Row));
        Assert.Equal(Tile.Wood, birch.Journey!.TileAt(spot.X, spot.Row));
        Assert.Equal(2, ash.Journey.Pack[Tile.Wood]);
    }

    [Fact]
    public void Someone_who_comes_later_sees_what_was_built_before_and_its_echoes()
    {
        var realm = new Realm(random: new Random(5)) { Arrivals = (Table.Middle.Turn(Dial.Grass, 1), 0) };
        for (var x = -8; x < 8; x++) for (var row = 0; row < 3; row++) realm.Lands.Change(Table.Middle, x, 340 + row, Tile.Wood);
        realm.Claims.Place("Rowan", Table.Middle, 0, 339);
        using var table = new Table(realm);
        var ash = table.Seat("ash", () => 5);
        table.Run(60);
        for (var x = -20; x < 20; x++) Assert.True(ash.Lands!.At(Table.Middle.Turn(Dial.Grass, 1), x).IsSameAs(realm.Lands.At(Table.Middle.Turn(Dial.Grass, 1), x)));
        Assert.Contains(Enumerable.Range(330, 20), row => ash.Journey!.TileAt(0, row) == Tile.Wood);
        Assert.NotNull(ash.Claims.Of("Rowan"));
    }

    [Fact]
    public void Nobody_is_told_where_far_off_strongholds_are_until_they_come_near()
    {
        var realm = new Realm(random: new Random(5)) { Arrivals = (Table.Middle, 0) };
        var secret = Table.Middle.Turn(Dial.Ore, 5).Turn(Dial.Soil, 5);
        for (var n = 0; n < 12; n++) realm.Lands.Change(secret, 5000 + n, 300, Tile.Stone);
        realm.Claims.Place("Rowan", secret, 5000, 299);
        using var table = new Table(realm);
        var ash = table.Seat("ash", () => 3);
        table.Run(60);
        Assert.Null(ash.Claims.Of("Rowan"));
        Assert.Equal(0, ash.Edits!.CountIn(secret));
        // Another square laid there while they are far off isn't mentioned either.
        realm.Lands.Change(secret, 5020, 300, Tile.Stone);
        table.Run(20);
        Assert.Empty(ash.Edits.Touched);

        Go(secret.Turn(Dial.Ore, -4));
        Assert.Equal(13, ash.Edits.CountIn(secret));
        Assert.NotNull(ash.Claims.Of("Rowan"));
        realm.Lands.Change(secret, 5021, 300, Tile.Stone);
        table.Run(20);
        Assert.Equal(14, ash.Edits.CountIn(secret));

        // And it is forgotten when it is far behind.
        Go(secret.Turn(Dial.Hills, 6).Turn(Dial.Water, 8).Turn(Dial.Crags, 7));
        Assert.Null(ash.Claims.Of("Rowan"));
        Assert.Equal(0, ash.Edits.CountIn(secret));

        void Go(DimensionId to)
        {
            table["ash"].Journey.Curtain.Jump(to, table["ash"].Journey.Body.Column);
            table.Run(60);
            Assert.Equal(to, ash.Journey!.Here);
        }
    }

    [Fact]
    public void A_team_is_told_where_its_strongholds_are_and_nobody_else_is()
    {
        var realm = new Realm(random: new Random(5)) { Arrivals = (Table.Middle, 0) };
        var secret = Table.Middle.Turn(Dial.Ore, 5).Turn(Dial.Soil, 5);
        using var table = new Table(realm);
        var (ash, birch, cedar) = (table.Seat("ash", () => 3), table.Seat("birch", () => 4), table.Seat("cedar"));
        table.Run(30);
        realm.Claims.Place("ash", secret, 2400, 299);
        table.Run(20);
        Assert.Equal((1, null, null), (ash.Claims.All.Count(), birch.Claims.Of("ash"), cedar.Claims.Of("ash")));

        ash.TeamUp("birch");
        table.Run(20);
        Assert.Equal(Bond.AskedYou, Assert.Single(birch.Company, p => p.Name == "ash").Bond);
        Assert.Equal(new Notice(NoticeKind.TeamAsked, "ash"), Notices(birch).Last());
        birch.TeamUp("ash");
        table.Run(20);
        Assert.Equal(["ash", "birch"], birch.Claims.Teams.Of("birch"));
        Assert.Equal(secret, birch.Claims.HomeOf("birch")!.Dimension);
        realm.Claims.Place("birch", secret, 2401, 299);
        realm.Claims.Grow("ash", 10);
        table.Run(20);
        foreach (var guest in new[] { ash, birch }) Assert.Equal(realm.Claims.StrongholdOf("ash")!.Claims, guest.Claims.StrongholdOf("birch")!.Claims);
        Assert.Empty(cedar.Claims.All);
        // Where it is, but not what has been built there, until they come near.
        realm.Lands.Change(secret, 2402, 300, Tile.Stone);
        table.Run(10);
        Assert.Empty(birch.Edits!.Touched);

        // Going there and far away again, they still know of it. Someone else only knew while they were near.
        foreach (var name in new[] { "birch", "cedar" }) table[name].Journey.Curtain.Jump(secret, 0);
        table.Run(30);
        Assert.Equal((2, 1), (birch.Claims.All.Count(), cedar.Claims.Strongholds.Count()));
        foreach (var name in new[] { "birch", "cedar" }) table[name].Journey.Curtain.Jump(secret.Turn(Dial.Hills, 6).Turn(Dial.Water, 8).Turn(Dial.Crags, 7), 0);
        table.Run(60);
        Assert.Equal((2, 0), (birch.Claims.All.Count(), cedar.Claims.All.Count()));

        birch.PartWith("birch");
        table.Run(20);
        Assert.Empty(birch.Claims.All);
        Assert.Empty(birch.Claims.Teams.All);
        Assert.Equal((1, 1), (birch.Journey!.Has(Tile.ClaimStone), ash.Claims.All.Count()));
        Assert.Equal(realm.Claims.StrongholdOf("ash")!.Wide, ash.Claims.StrongholdOf("ash")!.Wide);
        Assert.Equal([GuestState.Inside, GuestState.Inside, GuestState.Inside], new[] { ash, birch, cedar }.Select(g => g.State));

        static List<Notice> Notices(Guest guest)
        {
            var all = new List<Notice>();
            while (guest.TryGetNotice(out var notice)) all.Add(notice);
            return all;
        }
    }

    /// <summary>Teams form and break up, stones come and go and people jump between dimensions, and every guest's own book of claims goes on agreeing with the host's.</summary>
    [Fact]
    public void Every_guest_knows_the_same_team_world() =>
        Gen.Select(Gen.Int[0, 3], Gen.Int[0, 9], Gen.Int[0, 3], Gen.Int[0, 6], Gen.Int[0, 25]).Array[10, 50].Sample(deeds =>
        {
            var realm = new Realm(random: new Random(5)) { Arrivals = (Table.Middle, 0) };
            // Near enough to each other in part to be told of together, and the rest far away.
            DimensionId[] places = [Table.Middle, Table.Middle.Turn(Dial.Ore, 1), Table.Middle.Turn(Dial.Ore, 5).Turn(Dial.Soil, 5), Table.Middle.Turn(Dial.Hills, 6).Turn(Dial.Water, 8).Turn(Dial.Crags, 7)];
            using var table = new Table(realm);
            string[] names = ["ash", "birch", "cedar", "elm"];
            Guest[] guests = [table.Seat("ash", () => 2), table.Seat("birch"), table.Seat("cedar"), table.SeatOwner("elm")];
            table.Run(8);
            foreach (var (who, deed, with, x, wait) in deeds)
            {
                switch (deed)
                {
                    case < 3:
                        guests[who].TeamUp(names[with]);
                        guests[with].TeamUp(names[who]);
                        break;
                    case 3: guests[who].PartWith(names[with]); break;
                    case 4: realm.Claims.Remove(names[who]); break;
                    case 5: realm.Claims.Grow(names[who], 5); break;
                    case 6: table[names[who]].Journey.Curtain.Jump(places[with], 0); break;
                    default:
                        var beside = realm.Claims.Of(names[with]);
                        realm.Claims.Place(names[who], beside?.Dimension ?? places[with], beside is null ? 40 * x : beside.X + x % 3 - 1, beside is null ? 300 : beside.Row + 1);
                        break;
                }
                table.Run(wait);
            }
            table.Run(40);
            for (var n = 0; n < guests.Length; n++)
            {
                Assert.True(guests[n].State == GuestState.Inside, guests[n].Parting);
                var (host, view) = (realm.Claims, table[names[n]].Journey.Curtain.InView.ToArray());
                Assert.Equal(host.Teams.Of(names[n]), guests[n].Claims.Teams.Of(names[n]));
                foreach (var land in host.Strongholds)
                {
                    var known = guests[n].Claims.Strongholds.SingleOrDefault(l => l.Claims[0] == land.Claims[0]);
                    if (known is not null) Assert.Equal(land.Claims, known.Claims);
                    else Assert.False(host.IsTheirs(names[n], land) || view.Any(v => v.ClicksTo(land.Dimension) <= 6), $"{names[n]} wasn't told of {land.Claims[0]}");
                    // They have been far from it for long enough, and it isn't their team's.
                    if (!host.IsTheirs(names[n], land) && view.All(v => v.ClicksTo(land.Dimension) > 14)) Assert.Null(known);
                }
                // And they know of nothing that isn't so.
                Assert.All(guests[n].Claims.All, c => Assert.Equal(c, host.Of(c.Holder)));
            }
        }, iter: 60);

    [Fact]
    public void Nobody_can_move_faster_than_time()
    {
        using var table = new Table();
        using var key = Identity.New();
        var (here, there) = MemoryLink.Pair();
        table.Host.Accept(here);
        table.Host.Step();
        Assert.True(there.TryReceive(out var hello));
        var nonce = ((Tell.Hello)Wire.ReadTell(hello)).Nonce;
        there.Send(Wire.Write(new Ask.Enter(Wire.Protocol, "hasty", key.PublicKey, key.Sign(nonce, default, "hasty"), [])));
        table.Host.Step();
        var from = table["hasty"].Journey.Body.X;
        uint tick = 1;
        for (var n = 0; n < 300; n++)
        {
            // Ten ticks of running for every one that passes.
            there.Send(Wire.Write(new Ask.Act(tick, [.. Enumerable.Repeat(new Intent { Walk = 1, Run = true, Jump = n % 40 < 15 }, 10)])));
            tick += 10;
            table.Host.Step();
        }
        Assert.InRange(table["hasty"].Journey.Body.X - from, 5, (300 * 1.02 + 30) / 60 * Build.Person.Run);
        Assert.True(there.IsOpen);
    }

    [Fact]
    public void A_flood_of_messages_holds_nobody_up()
    {
        using var table = new Table();
        var ash = table.Seat("ash");
        table.Run(5);
        using var key = Identity.New();
        var (here, there) = MemoryLink.Pair();
        table.Host.Accept(here);
        table.Host.Step();
        Assert.True(there.TryReceive(out var hello));
        there.Send(Wire.Write(new Ask.Enter(Wire.Protocol, "loud", key.PublicKey, key.Sign(((Tell.Hello)Wire.ReadTell(hello)).Nonce, default, "loud"), [])));
        var shout = Wire.Write(new Ask.Say("AAAA"));
        for (var n = 0; n < 100_000; n++) there.Send(shout);
        var started = System.Diagnostics.Stopwatch.StartNew();
        table.Run(120);
        Assert.True(started.ElapsedMilliseconds < 2000, $"{started.ElapsedMilliseconds} ms");
        var heard = 0;
        while (ash.TryGetSaying(out var said)) if (said.Who == "loud") heard++;
        Assert.InRange(heard, 1, 6);
    }

    [Fact]
    public void The_door_is_kept()
    {
        using var table = new Table(rules: new HostRules { Password = "open up", MostPlayers = 2 });
        using var ashKey = Identity.New();
        Assert.Contains("asks for a password", Try("ash", null, ashKey));
        Assert.Contains("isn't the password", Try("ash", "let me in", ashKey));
        Assert.Contains("need a name", Try("<>", "open up"));
        Assert.Null(Try("ash", "open up", ashKey));
        Assert.Contains("already here", Try("birch", "open up", ashKey));
        Assert.Contains("called ASH", Try("ASH", "open up"));
        Assert.Null(Try("birch", "open up"));
        Assert.Contains("full", Try("cedar", "open up"));
        Assert.Equal(["ash", "birch"], table.Realm.Here.Select(t => t.Name).Order());
        Assert.True(table.Host.Kick("BIRCH"));
        table.Run(5);
        Assert.Equal(["ash"], table.Realm.Here.Select(t => t.Name));

        string? Try(string name, string? password, Identity? key = null)
        {
            var guest = table.Seat(name, null, password, key);
            table.Run(5);
            return guest.Parting;
        }
    }

    [Fact]
    public void A_link_that_comes_after_the_host_has_closed_is_closed_too()
    {
        using var host = new Host(new Realm(random: new Random(5)) { Arrivals = (Table.Middle, 0) });
        host.Dispose();
        var (here, there) = MemoryLink.Pair();
        host.Accept(here);
        Assert.False(here.IsOpen);
        Assert.False(there.IsOpen);
    }

    [Fact]
    public void Nobody_can_pass_off_someone_elses_proof_as_their_own()
    {
        using var ash = Identity.New();
        byte[] nonce = [1, 2, 3], link = [4, 5, 6];
        var proof = ash.Sign(nonce, link, "ash");
        Assert.Equal(ash.Key, Identity.Verify(ash.PublicKey, proof, nonce, link, "ash"));
        Assert.Null(Identity.Verify(ash.PublicKey, proof, [1, 2, 4], link, "ash"));
        // Someone in the middle, showing ash's proof on a link of their own.
        Assert.Null(Identity.Verify(ash.PublicKey, proof, nonce, [4, 5, 7], "ash"));
        Assert.Null(Identity.Verify(ash.PublicKey, proof, nonce, link, "birch"));
        using var other = Identity.New();
        Assert.Null(Identity.Verify(other.PublicKey, proof, nonce, link, "ash"));
        Assert.Null(Identity.Verify([1, 2, 3], proof, nonce, link, "ash"));
        Assert.NotEqual(Identity.ProvePassword("x", nonce, link), Identity.ProvePassword("x", nonce, [9]));
    }

    [Fact]
    public void Quests_and_talk_reach_the_screen()
    {
        using var table = new Table(new Realm(random: new Random(5)));
        var ash = table.Seat("ash", () => 4);
        table.Run(60);
        var tansy = table.Realm.Town.Villagers.Single(v => v.Trade == Trade.Gathering);
        table.Run(60 * 15, (g, _) => new Intent { Walk = Math.Abs(tansy.X - g.Journey!.Body.X) < 1.5 ? 0 : Math.Sign(tansy.X - g.Journey.Body.X) });
        var offer = ash.Quests.Offers(ash.Lands!.Seed, ash.Named, Trade.Gathering)[2];
        ash.Take(Trade.Gathering, 2);
        table.Run(20);
        Assert.Equal(offer, Assert.Single(ash.Quests.Taken).Quest);
        table["ash"].Journey.Pack.Add(offer.Tile, offer.Count);
        ash.Talk(Trade.Gathering);
        ash.Speak("done!\n");
        table.Run(20);
        Assert.Equal(1, ash.Quests.Finished);
        Assert.Equal(offer.Lamps, ash.Journey!.Pack[Tile.Lamp]);
        var notices = new List<Notice>();
        while (ash.TryGetNotice(out var notice)) notices.Add(notice);
        Assert.Contains(notices, n => n.Kind == NoticeKind.QuestDone);
        var said = new List<(string, string)>();
        while (ash.TryGetSaying(out var words)) said.Add(words);
        Assert.Contains(("ash", "done!"), said);
    }

    [Fact]
    public void Making_things_over_a_connection_and_seeing_what_others_wear()
    {
        using var table = new Table(new Realm(random: new Random(5), mode: Mode.Hardcore) { Arrivals = (Table.Middle, 0) });
        var (ash, birch) = (table.Seat("ash", () => 4), table.Seat("birch", () => 6));
        table.Run(60);
        Assert.Equal((Mode.Hardcore, Mode.Hardcore), (ash.Mode, birch.Mode));
        foreach (var (item, count) in new (Item, int)[] { (Tile.Wood, 40), (Tile.Stone, 40), (Good.Hide, 20), (Tile.WeaponBench1, 1), (Tile.ArmorBench1, 1) }) table["ash"].Journey.Pack.Add(item, count);
        table.Run(20);
        foreach (var bench in new[] { Tile.WeaponBench1, Tile.ArmorBench1 })
        {
            var spot = Enumerable.Range(-5, 11).Select(x => new Spot(x, ash.Journey!.ColumnAt(x).Surface - 1)).First(s => ash.Journey!.CanPlace(s, bench));
            table.Run(1, (g, _) => g == ash ? new Intent { Place = spot, Holding = bench } : new Intent());
            table.Run(20);
        }
        Item[] wanted = [new(Gear.Spear, Grade.Stone), new(Gear.Helm, Grade.Hide)];
        foreach (var item in wanted) ash.Make(Craft.All.Single(r => r.Makes == item));
        table.Run(20, (_, _) => new Intent { Holding = wanted[0] });
        Assert.All(wanted, item => Assert.Equal(1, ash.Journey!.Pack[item]));
        Assert.Equal(new Outfit(wanted[0], Grade.Hide, null, null), birch.Others.Single(o => o.Name == "ash").Outfit);

        // Whatever someone drops can be seen by others, and is gone from sight when it is picked up.
        table.Realm.Leave("cedar", Table.Middle, 20.5, ash.Journey!.ColumnAt(20).Surface, [(Tile.Gold, 3)]);
        table.Run(20);
        Assert.Contains(birch.Others, o => o is { IsBundle: true, Name: "cedar" });
        table["birch"].Journey.Body.State = table["birch"].Journey.Body.State with { X = 20.5, Feet = ash.Journey.ColumnAt(20).Surface };
        table.Run(20);
        birch.PickUp();
        table.Run(30);
        Assert.DoesNotContain(ash.Others, o => o.IsBundle);
        Assert.Equal(3, birch.Journey!.Pack[Tile.Gold]);
    }

    [Fact]
    public void Who_someone_is_reaches_their_screen_and_what_they_let_go_of_reaches_everyones()
    {
        using var table = new Table(new Realm(random: new Random(5)) { Arrivals = (Table.Middle, 0), Schooling = 130 });
        var (ash, birch) = (table.Seat("ash", () => 4), table.Seat("birch", () => 9));
        table.Run(60);
        Assert.Equal((CharacterClass.None, 3, 4), (ash.Journey!.Character.Class, ash.Journey.Character.Level, ash.Journey.Character.Unspent));
        ash.Raise(AttributeKind.Strength); // Not before they have said what they are.
        ash.Choose(CharacterClass.Smith);
        ash.Choose(CharacterClass.Fighter); // It is too late to change.
        for (var n = 0; n < 6; n++) ash.Raise(AttributeKind.Skill);
        table.Run(20);
        Assert.Equal(table["ash"].Journey.Character.State, ash.Journey.Character.State);
        Assert.Equal((CharacterClass.Smith, 10, 0), (ash.Journey.Character.Class, ash.Journey.Character[AttributeKind.Skill], ash.Journey.Character.Unspent));

        Assert.Equal(Looks.Of("ash"), Assert.Single(birch.Others, o => o.Name == "ash").Looks);
        var looks = Looks.Any(new Random(8));
        ash.Dress(looks);
        table.Run(30);
        Assert.Equal((looks, looks), (ash.Journey.Character.Looks, Assert.Single(birch.Others, o => o.Name == "ash").Looks));
        Assert.Equal(CharacterClass.Smith, ash.Journey.Character.Class);

        table["ash"].Journey.Pack.Add(Tile.Gold, 8);
        ash.Drop(Tile.Gold, 5);
        table.Run(30);
        Assert.Equal(3, ash.Journey.Pack[Tile.Gold]);
        var heap = Assert.Single(birch.Others, o => o.IsBundle);
        Assert.Equal("ash", heap.Name);
        Assert.True(birch.Journey!.IsBeside(heap.Dimension, heap.X, heap.Feet));
        birch.PickUp();
        table.Run(30);
        Assert.Equal(5, birch.Journey.Pack[Tile.Gold]);
        Assert.DoesNotContain(ash.Others, o => o.IsBundle);
    }

    [Fact]
    public void Two_people_at_one_chest_both_see_what_the_other_does_and_nobody_else_is_told()
    {
        using var table = new Table(new Realm(random: new Random(5), mode: Mode.Hardcore) { Arrivals = (Table.Middle, 0) });
        var (ash, birch) = (table.Seat("ash", () => 4), table.Seat("birch", () => 9));
        table.Run(60);
        foreach (var (item, count) in new (Item, int)[] { (Tile.Gold, 30), (Tile.Chest, 2) }) table["ash"].Journey.Pack.Add(item, count);
        table.Run(20);
        var at = Enumerable.Range(-5, 10).Select(x => new Spot(x, ash.Journey!.ColumnAt(x).Surface - 1))
            .First(s => ash.Journey!.CanPlace(s, Tile.Chest) && ash.Journey.CanPlace(s with { X = s.X + 1 }, Tile.Chest));
        foreach (var spot in new[] { at, at with { X = at.X + 1 } }) table.Run(20, (g, n) => g == ash && n == 0 ? new Intent { Place = spot, Holding = Tile.Chest } : new Intent());
        Assert.Equal((Tile.ChestWest, Tile.ChestEast), (birch.Journey!.TileAt(at.X, at.Row), birch.Journey.TileAt(at.X + 1, at.Row)));

        ash.Open(at);
        table.Run(20);
        Assert.True(ash.Journey!.Opened!.IsDouble);
        ash.PutIn(Tile.Gold, 25);
        table.Run(20);
        Assert.Equal((25, 5), (ash.Journey.Opened!.Holds[Tile.Gold], ash.Journey.Pack[Tile.Gold]));
        Assert.Null(birch.Journey.Opened);
        birch.Open(at with { X = at.X + 1 });
        table.Run(30);
        birch.TakeOut(Tile.Gold, 10);
        table.Run(30);
        Assert.All(new[] { ash, birch }, g => Assert.Equal(15, g.Journey!.Opened!.Holds[Tile.Gold]));
        Assert.Equal(10, birch.Journey.Pack[Tile.Gold]);

        // It is shut at once for whoever shuts it, even with news of it still on the way.
        ash.PutIn(Tile.Gold, 5);
        birch.Shut();
        for (var n = 0; n < 40; n++)
        {
            table.Run(1);
            Assert.Null(birch.Journey.Opened);
        }
        // Once the land is somebody's, nobody else has any business in it.
        birch.Open(at);
        table.Run(30);
        Assert.NotNull(birch.Journey.Opened);
        table.Realm.Claims.Place("ash", Table.Middle, at.X + 3, at.Row);
        table.Run(30);
        Assert.Null(birch.Journey.Opened);
        Assert.Equal(20, ash.Journey.Opened!.Holds[Tile.Gold]);
    }

    [Fact]
    public void Whoever_leaves_finds_everything_where_they_left_it()
    {
        using var table = new Table();
        using var key = Identity.New();
        var ash = table.Seat("ash", null, null, key);
        table.Run(60 * 5, (_, n) => Wander(n, 9));
        table["ash"].Journey.Pack.Add(Tile.Gold, 2);
        table["ash"].Journey.Pack.Add(Tile.Glass, 5);
        table.Run(5);
        // What is new to them finds itself a place, and from then on it is theirs to move.
        Assert.Equal((31, 32, 39), (ash.Belt.PlaceOf(Tile.Gold), ash.Belt.PlaceOf(Tile.Glass), ash.Belt.PlaceOf(Tile.ClaimStone)));
        ash.Arrange(ash.Belt.With(4, Tile.Glass).Without(Tile.Gold));
        table.Run(5);
        var (x, here) = (table["ash"].Journey.Body.X, table["ash"].Journey.Here);
        ash.Dispose();
        table.Run(2);
        Assert.Empty(table.Realm.Here);
        ash = table.Seat("ash", null, null, key);
        table.Run(5);
        Assert.Equal(Belt.Empty.With(4, Tile.Glass).With(39, Tile.ClaimStone), ash.Belt);
        Assert.Equal(ash.Belt, table["ash"].Belt);
        Assert.Equal((x, here, 2), (table["ash"].Journey.Body.X, table["ash"].Journey.Here, table["ash"].Journey.Pack[Tile.Gold]));
    }
}

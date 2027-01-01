using System.Net.Sockets;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net.Tests;

public class WireTests
{
    private static readonly Gen<DimensionId> Id = Gen.ULong[0, DimensionId.Count - 1].Select(c => new DimensionId(c));
    private static readonly Gen<Spot> Spots = Gen.Select(Gen.Int[-900_000, 900_000], Gen.Int[-5, 1100], (x, row) => new Spot(x, row));

    private static readonly Item[] Things = [default, Tile.Lamp, Tile.BuilderBench3, Good.Dust, .. Craft.All.Select(r => r.Makes)];

    [Fact]
    public void Wants_arrive_as_they_were_sent() =>
        Gen.Select(Gen.Float[-1, 1], Gen.Int[0, 255], Spots, Spots, Spots, Gen.Int[0, Things.Length - 1], Gen.Int[0, 11]).Sample((walk, flags, a, b, c, tile, dial) =>
        {
            var want = Wire.AsSent(new Intent
            {
                Walk = walk, Run = (flags & 1) != 0, Jump = (flags & 2) != 0, Down = (flags & 64) != 0, Holding = Things[tile], Turning = (flags & 4) != 0 ? (Dial)dial : null,
                Dig = (flags & 8) != 0 ? a : null, Place = (flags & 16) != 0 ? b : null, Strike = (flags & 32) != 0 ? c : null, Card = (flags & 128) != 0 ? dial : null,
            });
            var back = Assert.IsType<Ask.Act>(Wire.ReadAsk(Wire.Write(new Ask.Act(77, [want, want]))));
            Assert.Equal((77u, 2), (back.First, back.Wants.Count));
            Assert.Equal(want, back.Wants[1]);
        });

    [Fact]
    public void A_moment_arrives_as_it_was_sent() =>
        Gen.Select(Id, Id, Gen.Int[0, Curtain.Span], Gen.Double[-1e6, 1e6], Gen.Int[0, 4]).Sample((a, b, split, x, kind) =>
        {
            Sighting[] others = [new(3, null, "birch", a, 12.5, 300.25, -1) { Rides = 12 }, new(4, (BeastKind)kind, "", b, -7, 299, 1) { Grounded = false }, new(6, BeastKind.BanditChief, "", b, -7, 299, 1) { Swing = 51 / 255f, IsCorrupted = true },
                new(5, null, "cedar", a, 3, 280, 1) { Outfit = new Outfit(Things[^1], Grade.EnhancedCrystal, null, Grade.Hide, IsHoldingCard: true) }, new(3, null, "ash", b, 90, 310, 1) { IsBundle = true },
                new(8, null, "Quill", a, -3, 305, -1) { Vendor = VendorKind.Tinker, Looks = Looks.Of("Quill") }];
            (int, Motion)[] moving = [(12, new Motion(new Spot(4095, 300)) { Way = -1, Progress = split / 200.0, Speed = 7.25, Goal = new Spot(4090, 299), IsSettled = false }),
                (2, new Motion(new Spot(7, 1)) { IsSettled = false, IsTurned = true, Progress = 0.5 }), (3, new Motion(new Spot(7, 1)) { Way = -1, IsTurned = true, Progress = 1 }), (4, new Motion(new Spot(0, 1023)))];
            Flight[] flights = [new(7, MissileKind.Arrow, a, -12.5, 288.25, 26, -4.5), new(8, MissileKind.Rock, b, 3, 1, 0, 60)];
            Snare[] snares = [new(a, new Spot(4095, 300), TrapPhase.Sprung, 1), new(b, new Spot(0, 1023), (TrapPhase)(kind % 3), 0)];
            var sent = new Tell.Moment(9, new BodyState(x, 301.5, -3, 0.25, true, -1),
                new CurtainState((int)x, split % 23 - 11, kind == 0 ? null : (Dial)(split % 12), b, true, [.. Enumerable.Range(0, Curtain.Span).Select(n => n < split ? a : b)], kind == 2 ? a : null), 55.5f, 0, kind == 1 ? null : new Heart(2.5, 280.25, (Mood)kind, 0.75f, [.. Enumerable.Range(-3, split % 13)]), moving, others, flights, snares);
            var back = Assert.IsType<Tell.Moment>(Wire.ReadTell(Wire.Write(sent)));
            Assert.Equal(sent.Body, back.Body);
            Assert.Equal(sent.Heart?.Marks, back.Heart?.Marks);
            Assert.Equal(sent.Heart, back.Heart is { } heart ? heart with { Marks = sent.Heart!.Marks } : null);
            Assert.Equal(sent.Curtain.Stamps, back.Curtain.Stamps);
            Assert.Equal(sent.Curtain with { Stamps = back.Curtain.Stamps }, back.Curtain);
            Assert.Equal(others, back.Others);
            Assert.Equal(moving, back.Moving);
            Assert.Equal(flights, back.Flights);
            Assert.Equal(snares, back.Snares);
        });

    [Fact]
    public void A_chest_arrives_as_it_was_sent_and_one_that_is_too_full_is_refused() =>
        Gen.Select(Id, Gen.Int[0, 4095], Gen.Int[1, 1000], Gen.Bool, Gen.Int[1, 260].Array[0, 14]).Sample((id, x, row, isDouble, counts) =>
        {
            (Item Item, int Count)[] holds = [.. counts.Select((count, n) => (Things[n + 1], count)).DistinctBy(h => h.Item1).OrderBy(h => h.Item1)];
            if (Chest.From(id, x, row, isDouble, holds) is not { } sent)
            {
                Assert.True(holds.Sum(h => (h.Count + 99) / 100) > (isDouble ? 40 : 20));
                return;
            }
            var back = Assert.IsType<Tell.ChestIs>(Wire.ReadTell(Wire.Write(new Tell.ChestIs(sent)))).Chest!;
            Assert.Equal((id, x, row, isDouble), (back.Dimension, back.X, back.Row, back.IsDouble));
            Assert.Equal(StoreKind.Burner, Assert.IsType<Tell.ChestIs>(Wire.ReadTell(Wire.Write(new Tell.ChestIs(Chest.From(id, x, row, false, [(Tile.Coal, 7)], StoreKind.Burner))))).Chest!.Kind);
            Assert.Equal(holds, back.List);
            Assert.Null(Assert.IsType<Tell.ChestIs>(Wire.ReadTell(Wire.Write(new Tell.ChestIs(null)))).Chest);
        });

    [Fact]
    public void Land_and_company_arrive_as_they_were_sent()
    {
        Claim[] claims = [new("ash", Table.Middle, 4095, 300, 24, 31), new("birch", Table.Middle, 0, 301, 0, 512)];
        var land = Assert.IsType<Tell.LandIs>(Wire.ReadTell(Wire.Write(new Tell.LandIs(Stronghold.From(claims)!)))).Land;
        Assert.Equal(claims, land.Claims);
        Assert.Equal((4071, 24 + 31 + 512 + 2), (land.First, land.Wide));
        Person[] people = [new("birch", Bond.Teammate, false, true), new("ash", Bond.You, true, true), new("elm", Bond.AskedYou, true, false)];
        Assert.Equal(people, Assert.IsType<Tell.CompanyIs>(Wire.ReadTell(Wire.Write(new Tell.CompanyIs(people)))).People);
        Assert.Equal(new Ask.TeamUp("elm"), Wire.ReadAsk(Wire.Write(new Ask.TeamUp("elm"))));
        Assert.Equal(new Ask.PartWith("ash"), Wire.ReadAsk(Wire.Write(new Ask.PartWith("ash"))));
        // The bytes of a stronghold that nobody could hold: the same, but with both of its stones one person's.
        var bytes = Wire.Write(new Tell.LandIs(land));
        var second = bytes.AsSpan().IndexOf("birch"u8);
        Assert.Throws<InvalidDataException>(() => Wire.ReadTell([.. bytes[..(second - 1)], 3, .. "ash"u8, .. bytes[(second + 5)..]]));
    }

    [Fact]
    public void Something_that_moves_arrives_as_it_was_sent_unless_nothing_could_be_built_like_that()
    {
        var pieces = new Dictionary<(int, int), Tile> { [(0, 0)] = Tile.Platform, [(-1, 0)] = Tile.Platform, [(-1, -1)] = Tile.Glass };
        var bytes = Wire.Write(new Tell.MachinesAre([Machine.From(7, MachineKind.Platform, Table.Middle, false, new Motion(new Spot(3, 200)) { Progress = 0.25, Goal = new Spot(3, 190), IsSettled = false }, [.. pieces.Select(p => (p.Key, p.Value))])!]));
        var back = Assert.Single(Assert.IsType<Tell.MachinesAre>(Wire.ReadTell(bytes)).Machines);
        Assert.Equal((7, MachineKind.Platform, Table.Middle, 0.25), (back.Number, back.Kind, back.Dimension, back.Motion.Progress));
        Assert.Equal(pieces.OrderBy(p => p.Key), back.Pieces.OrderBy(p => p.Key));
        // The same, but with the last block a square too far off to be joined on, or one that can't be carried.
        foreach (var (off, to) in new[] { (2, (byte)5), (1, (byte)Tile.ClaimStone), (1, (byte)Tile.Bedrock) })
        {
            var bad = bytes.ToArray();
            bad[^off] = to;
            Assert.Throws<InvalidDataException>(() => Wire.ReadTell(bad));
        }
        Assert.Equal(new Ask.Work(new Spot(-4, 9)), Wire.ReadAsk(Wire.Write(new Ask.Work(new Spot(-4, 9)))));
        var fit = new Tell.Fit(Table.Middle, 9, 300, default(Fitting).With(Part.Button).Wire(true).Switch(true));
        Assert.Equal(fit, Wire.ReadTell(Wire.Write(fit)));
        Assert.Throws<InvalidDataException>(() => Wire.ReadTell(Wire.Write(fit with { Fitting = new Fitting(0x40 | (int)Part.WallTrack) })));
    }

    [Fact]
    public void A_belt_arrives_as_it_was_sent_unless_nobody_could_arrange_it() =>
        Gen.Int[0, Things.Length - 1].Array[Belt.Places].Sample(which =>
        {
            Item[] places = [.. which.Select(w => Things[w])];
            byte[] sent = [22, .. places.SelectMany(i => BitConverter.GetBytes(i.Code))];
            if (places.Where(i => !i.IsNothing).GroupBy(i => i).Any(g => g.Count() > 1))
            {
                Assert.Throws<InvalidDataException>(() => Wire.ReadAsk(sent));
                // The same, with only the first of each left.
                var seen = new HashSet<Item>();
                places = [.. places.Select(i => seen.Add(i) ? i : default)];
                sent = [22, .. places.SelectMany(i => BitConverter.GetBytes(i.Code))];
            }
            var belt = Assert.IsType<Ask.Arrange>(Wire.ReadAsk(sent)).Belt;
            Assert.Equal(places, belt.List);
            Assert.Equal(belt, Assert.IsType<Tell.BeltIs>(Wire.ReadTell(Wire.Write(new Tell.BeltIs(belt)))).Belt);
        }, iter: 300);

    [Fact]
    public void Vendors_sealed_cards_and_rounds_arrive_as_they_were_sent()
    {
        var stall = new Stall(9, VendorKind.Cryptographer, "Quill", 3, [(new Deal(Tile.Coal, 20, Good.Fiber, 14), 2), (new Deal(Things[^1], 1, Tile.Silver, 300), 0)], (Good.Dust, 3));
        var back = Assert.IsType<Tell.StallIs>(Wire.ReadTell(Wire.Write(new Tell.StallIs(stall)))).Stall!;
        Assert.Equal(stall.Deals, back.Deals);
        Assert.Equal(stall, back with { Deals = stall.Deals });
        Assert.Null(Assert.IsType<Tell.StallIs>(Wire.ReadTell(Wire.Write(new Tell.StallIs(null)))).Stall);
        var many = stall with { Deals = [.. Enumerable.Repeat(stall.Deals[0], Stall.MostDeals + 1)] };
        Assert.Throws<InvalidDataException>(() => Wire.ReadTell(Wire.Write(new Tell.StallIs(many))));

        foreach (Tell tell in new Tell[] { new Tell.RoundsAre(new Rounds(4, 2, Outcome.Beaten, "ash, birch")), new Tell.RoundsAre(new Rounds(0, 1, Outcome.Taken, "")), new Tell.BlightIs(new(Blight.Cleared, 0)), new Tell.SealedIs(7, new SealedCard(new Card(Table.Middle, 9, 300), "ash")) })
            Assert.Equal(tell, Wire.ReadTell(Wire.Write(tell)));
        foreach (Tell tell in new Tell[] { new Tell.RoundsAre(new Rounds(1, 0, (Outcome)9)), new Tell.RoundsAre(new Rounds(1, -1, Outcome.Beaten)), new Tell.RoundsAre(new Rounds(1, 0)), new Tell.BlightIs(new(double.NaN, 0)), new Tell.BlightIs(new(-1.5, 0)), new Tell.SealedIs(7, new SealedCard(new Card(Table.Middle, 5000, 300), "ash")) })
            Assert.Throws<InvalidDataException>(() => Wire.ReadTell(Wire.Write(tell)));
        foreach (Ask ask in new Ask[] { new Ask.Hail(12), new Ask.Hail(null), new Ask.Barter(3), new Ask.Seal(200), new Ask.Unseal(Item.Sealed(5)), new Ask.Mend(new Spot(4095, 300)), new Ask.Insure() })
            Assert.Equal(ask, Wire.ReadAsk(Wire.Write(ask)));

        // An insurance card's plan arrives as it was sent, and one no building could have is refused.
        var at = new Spot(10, 100);
        var plan = new Policy("ash", Table.Middle, at, new BuildingShape([(at, Tile.Wood)], []));
        var card = Assert.IsType<Tell.PolicyIs>(Wire.ReadTell(Wire.Write(new Tell.PolicyIs(3, plan))));
        Assert.Equal((3, plan.Holder, plan.Dimension, plan.At), (card.Number, card.On.Holder, card.On.Dimension, card.On.At));
        Assert.Equal(plan.Shape.Squares, card.On.Shape.Squares);
        var empty = new Policy("ash", Table.Middle, at, new BuildingShape([(at, Tile.Air)], []));
        Assert.Throws<InvalidDataException>(() => Wire.ReadTell(Wire.Write(new Tell.PolicyIs(3, empty))));
    }

    [Fact]
    public void A_deck_arrives_as_it_was_sent_unless_nobody_could_have_it()
    {
        Card[] taken = [new(Table.Middle, 4095, 300), new(DimensionId.Bottom, 0, 1)];
        Assert.Equal(taken, Assert.IsType<Tell.DeckIs>(Wire.ReadTell(Wire.Write(new Tell.DeckIs(taken)))).Taken);
        // The one of the town isn't sent, so there is room for one fewer.
        Assert.Equal(Deck.Most - 1, Assert.IsType<Tell.DeckIs>(Wire.ReadTell(Wire.Write(new Tell.DeckIs([.. Enumerable.Repeat(taken[0], Deck.Most - 1)])))).Taken.Count);
        foreach (var bad in new Card[][] { [.. Enumerable.Repeat(taken[0], Deck.Most)], [taken[0] with { X = 4096 }], [taken[0] with { Row = 0 }], [taken[0] with { Row = 5000 }] })
            Assert.Throws<InvalidDataException>(() => Wire.ReadTell(Wire.Write(new Tell.DeckIs(bad))));
        Assert.IsType<Ask.Snap>(Wire.ReadAsk(Wire.Write(new Ask.Snap())));
        Assert.Equal(new Ask.Discard(3), Wire.ReadAsk(Wire.Write(new Ask.Discard(3))));
    }

    [Fact]
    public void How_far_the_corruption_reaches_arrives_unless_it_is_nowhere_it_could_be()
    {
        foreach (var blight in new BlightState[] { new(Blight.Cleared, 0), new(0, 0), new(41.0625, 50), new(Blight.Most, Blight.Most), new(30, Blight.Most, true, true), new(3, 5, false, true) })
            Assert.Equal(blight, Assert.IsType<Tell.BlightIs>(Wire.ReadTell(Wire.Write(new Tell.BlightIs(blight)))).Blight);
        foreach (var blight in new BlightState[] { new(Blight.Cleared - 0.1, 0), new(Blight.Most + 0.1, Blight.Most + 0.1), new(double.NaN, 0), new(double.PositiveInfinity, 9), new(5, 4), new(3, double.NaN), new(30, 30, false, true) })
            Assert.Throws<InvalidDataException>(() => Wire.ReadTell(Wire.Write(new Tell.BlightIs(blight))));
    }

    [Fact]
    public void No_bytes_from_a_stranger_can_do_worse_than_be_refused() =>
        Gen.Select(Gen.Byte[0, 30], Gen.Byte.Array[0, 200]).Sample((kind, rest) =>
        {
            byte[] message = [kind, .. rest];
            try { Wire.ReadAsk(message); }
            catch (InvalidDataException) { }
            try { Wire.ReadTell(message); }
            catch (InvalidDataException) { }
        }, iter: 20_000);

    [Fact]
    public void A_host_survives_whatever_a_guest_sends() =>
        Gen.Select(Gen.Byte[0, 27], Gen.Byte.Array[0, 90]).Array[1, 12].Sample(messages =>
        {
            using var table = new Table();
            var honest = table.Seat("honest");
            var (here, there) = MemoryLink.Pair();
            table.Host.Accept(here);
            table.Run(2);
            foreach (var (kind, rest) in messages) there.Send([kind, .. rest]);
            table.Run(3);
            Assert.Equal(GuestState.Inside, honest.State);
        }, iter: 60);

    [Fact]
    public async Task Two_computers_can_play_together_over_the_internet()
    {
        var folder = Directory.CreateTempSubdirectory("shadows-");
        try
        {
            using var host = new Host(new Realm(random: new Random(5)) { Arrivals = (Table.Middle, 0) }, new HostRules { Password = "tea" });
            using var door = new Door(host, 0, Path.Combine(folder.FullName, "host.key"));
            var known = new KnownHosts(Path.Combine(folder.FullName, "known.txt"));
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var ashKey = Identity.Keep(Path.Combine(folder.FullName, "ash.key"));
            using var ashAgain = Identity.Keep(Path.Combine(folder.FullName, "ash.key"));
            Assert.Equal(ashKey.Key, ashAgain.Key);
            using var birchKey = Identity.New();
            using var ash = new Guest(await TlsLink.Dial("localhost", door.Port, known, stop.Token), ashKey, "ash", "tea");
            using var birch = new Guest(await TlsLink.Dial("localhost", door.Port, known, stop.Token), birchKey, "birch", "tea");
            using var cedar = new Guest(await TlsLink.Dial("localhost", door.Port, known, stop.Token), birchKey, "cedar", "coffee");
            Guest[] all = [ash, birch, cedar];

            for (var n = 0; n < 400; n++)
            {
                foreach (var guest in all)
                {
                    guest.Hear();
                    guest.Act(new Intent { Walk = guest == ash && n > 100 ? 1 : 0, Jump = n % 40 < 12 });
                }
                host.Step();
                await Task.Delay(5, stop.Token);
            }
            Assert.Equal((GuestState.Inside, GuestState.Inside), (ash.State, birch.State));
            Assert.Equal("That isn't the password.", cedar.Parting);
            Assert.True(ash.Journey!.Body.X > 2);
            // Seen a moment late, so a stride or two behind.
            Assert.InRange(birch.Others.Single(o => o.Name == "ash").X, ash.Journey.Body.X - 5, ash.Journey.Body.X);
            if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder.FullName, "ash.key")));

            // Something else answering at the same address is noticed.
            var port = door.Port;
            Assert.Contains($"localhost:{port} ", await File.ReadAllTextAsync(known.Path, stop.Token));
            await File.WriteAllTextAsync(known.Path, $"localhost:{port} {new string('0', 64)}\n", stop.Token);
            var refused = await Assert.ThrowsAsync<InvalidDataException>(() => TlsLink.Dial("localhost", port, known, stop.Token));
            Assert.Contains("isn't the server it was", refused.Message);

            // Someone who says nothing sensible is dropped, and everyone else plays on.
            using var rude = new TcpClient();
            await rude.ConnectAsync("localhost", port, stop.Token);
            await rude.GetStream().WriteAsync("GET / HTTP/1.1\r\n\r\n"u8.ToArray(), stop.Token);
            for (var n = 0; n < 60; n++)
            {
                ash.Hear();
                ash.Act(new Intent());
                host.Step();
                await Task.Delay(5, stop.Token);
            }
            Assert.Equal(GuestState.Inside, ash.State);

            host.Dispose();
            for (var n = 0; n < 200 && ash.State == GuestState.Inside; n++)
            {
                await Task.Delay(10, stop.Token);
                ash.Hear();
            }
            Assert.Equal("The host has closed.", ash.Parting);
        }
        finally { folder.Delete(true); }
    }

    [Theory]
    [InlineData("example.com", "example.com", Door.UsualPort)]
    [InlineData(" 192.168.1.5:9000 ", "192.168.1.5", 9000)]
    [InlineData("[::1]:9000", "::1", 9000)]
    [InlineData("::1", "::1", Door.UsualPort)]
    [InlineData("", null, 0)]
    [InlineData(":80", null, 0)]
    [InlineData("a b", null, 0)]
    [InlineData("example.com:99999", null, 0)]
    public void Addresses_are_read_the_way_people_write_them(string text, string? host, int port)
    {
        Assert.Equal(host is not null, Door.TryParse(text, out var gotHost, out var gotPort));
        if (host is not null) Assert.Equal((host, port), (gotHost, gotPort));
    }
}

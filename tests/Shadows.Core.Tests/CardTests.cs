using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class CardTests
{
    private const double Tick = 1 / 60.0;

    [Fact]
    public void Everyone_starts_with_a_card_of_the_town_and_can_never_lose_it()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var first = Assert.Single(ash.Journey.Deck.All);
        Assert.True(realm.Lands.Town.Covers(first.Dimension, first.X));
        realm.Discard(ash, 0);
        Assert.Same(first, Assert.Single(ash.Journey.Deck.All));
    }

    /// <summary>The point of a card: from anywhere, to the dimension on it, whichever way they walk.</summary>
    [Fact]
    public void Walking_either_way_with_a_card_held_gets_to_the_dimension_on_it_by_the_shortest_way() =>
        Gen.Select(Any.Id, Any.Id, Gen.Bool).Sample((from, to, isRight) =>
        {
            var (curtain, way, clicks) = (new Curtain(from, 0, new ClaimBook()), isRight ? 1 : -1, from.ClicksTo(to));
            for (var n = 1; n <= clicks; n++)
            {
                curtain.Follow(way * n * Curtain.ColumnsPerPull, null, to);
                Assert.Equal(clicks - n, curtain.Heading.ClicksTo(to));
            }
            // It is there, and stays there however much further they go.
            curtain.Follow(way * (clicks * Curtain.ColumnsPerPull + Curtain.Span), null, to);
            Assert.True(curtain.IsWhole);
            Assert.Equal(to, curtain.Heading);
        }, iter: 300);

    [Fact]
    public void Nothing_changes_where_it_can_be_seen_while_a_card_is_held() =>
        Gen.Select(Any.Id, Any.Id, Gen.Int[-3, 3].Array[5, 60]).Sample((from, to, steps) =>
        {
            var (curtain, at) = (new Curtain(from, 0, new ClaimBook()), 0);
            foreach (var step in steps)
            {
                var before = Enumerable.Range(at - Curtain.Reach, Curtain.Span).ToDictionary(x => x, curtain.At);
                curtain.Follow(at += step, null, to);
                foreach (var (x, id) in before) if (Math.Abs(x - at) <= Curtain.Reach) Assert.Equal(id, curtain.At(x));
            }
        }, iter: 200);

    [Fact]
    public void A_card_takes_somebody_on_foot_all_the_way_from_the_town_to_the_bottom_of_every_dial_and_back()
    {
        var realm = new Realm(random: new Random(3));
        var ash = Any.Enter(realm, "ash");
        Assert.True(ash.Journey.Deck.Restore([new Card(DimensionId.Bottom, 5, 300)]));
        foreach (var (which, way, to) in new[] { (1, 1, DimensionId.Bottom), (0, 1, Town.Dimension), (1, -1, DimensionId.Bottom), (0, -1, Town.Dimension) })
        {
            var seconds = Walk(ash, which, way, to);
            Assert.True(seconds < 180, $"it took {seconds:0} seconds");
        }
    }

    [Fact]
    public void A_hand_that_holds_up_a_card_does_nothing_else()
    {
        var realm = Any.NewRealm(x: 700);
        var ash = Any.Enter(realm, "ash");
        ash.Journey.Pack.Add(Tile.Wood, 9);
        Wait(realm, ash, 0.5);
        var under = new Spot(ash.Journey.Body.Column, (int)Math.Ceiling(ash.Journey.Body.Feet));
        var before = ash.Journey.TileAt(under.X, under.Row);
        for (var n = 0; n < 600; n++) realm.Act(ash, new Intent { Card = 0, Dig = under, Strike = under, Place = under with { Row = under.Row - 1 }, Holding = Tile.Wood, Turning = Dial.Grass });
        Assert.Equal(Any.Middle, ash.Journey.Curtain.Heading);
        Assert.Equal(before, ash.Journey.TileAt(under.X, under.Row));
        Assert.Equal(9, ash.Journey.Pack[Tile.Wood]);
        Assert.Same(ash.Journey.Deck.All[0], ash.Journey.CardInHand);
        Assert.True(Outfit.Of(ash.Journey).IsHoldingCard);
        // A card that isn't there is no card, and leaves their hands free.
        realm.Act(ash, new Intent { Card = 7, Holding = Tile.Wood });
        Assert.Null(ash.Journey.CardInHand);
        Assert.Equal((Item)Tile.Wood, ash.Journey.Held);
    }

    /// <summary>A card is a way to a dimension, and not a way past the walls that somebody has put up in it.</summary>
    [Fact]
    public void Nobody_comes_out_inside_a_claim_with_a_card()
    {
        for (var start = 0; start < 12; start++)
        {
            var claims = new ClaimBook();
            Assert.Equal(ClaimOutcome.Granted, claims.Place("birch", Town.Dimension.Turn(Dial.Grass, 3), 100, 300));
            var land = claims.StrongholdOf("birch")!;
            var curtain = new Curtain(land.Dimension.Turn(Dial.Light, 2).Turn(Dial.Air, 1), start, claims);
            var was = curtain.At(start);
            for (var x = start; x < 260; x++)
            {
                curtain.Follow(x, null, land.Dimension);
                var here = curtain.At(x);
                // Over its border on foot, or not at all.
                if (here == land.Dimension && land.Covers(x)) Assert.True(was == here || x == land.First, $"in at {x}");
                was = here;
            }
        }
    }

    [Fact]
    public void A_deck_is_full_at_twelve_and_has_room_again_when_one_is_thrown_away()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        for (var n = 0; n < Deck.Most; n++) realm.Snap(ash);
        Assert.Equal(Deck.Most, ash.Journey.Deck.All.Count);
        Assert.Equal([.. Enumerable.Range(2, Deck.Most - 1).Select(n => (NoticeKind.Snapped, n)), (NoticeKind.DeckFull, 0)], told.Select(n => (n.Kind, n.A)));
        realm.Discard(ash, 5);
        realm.Discard(ash, 99);
        Assert.Equal(Deck.Most - 1, ash.Journey.Deck.All.Count);
    }

    [Fact]
    public void A_deck_is_kept_through_a_death_and_through_a_save()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        var ash = Any.Enter(realm, "ash");
        Wait(realm, ash, 0.5);
        realm.Snap(ash);
        var taken = Assert.Single(ash.Journey.Deck.Taken);
        Assert.Equal(Any.Middle, taken.Dimension);
        for (var n = 0; n < 20 && ash.Journey.Fallen <= 0; n++)
        {
            ash.Journey.Hurt(60, 1, new Foe("birch"));
            Wait(realm, ash, 1);
        }
        Assert.True(ash.Journey.Fallen > 0);
        realm.Snap(ash);
        Wait(realm, ash, 5);
        Assert.Equal([taken], ash.Journey.Deck.Taken);

        using var stream = new MemoryStream();
        SavedRealm.Write(stream, realm);
        stream.Position = 0;
        var again = Any.Enter(SavedRealm.Read(stream), "ash");
        Assert.Equal([taken], again.Journey.Deck.Taken);
    }

    /// <summary>Runs one way with a card up, jumping at whatever is in the way, until it is all round them. Returns how long that took.</summary>
    internal static double Walk(Traveller who, int which, int way, DimensionId to)
    {
        var (journey, stuck, was, ticks) = (who.Journey, 0, who.Journey.Body.X, 0);
        while (journey.Here != to || !journey.Curtain.IsWhole)
        {
            Assert.True(++ticks < 60 * 240, $"stuck at {journey.Body.X:0} with {journey.Curtain.Heading.ClicksTo(to)} clicks to go");
            stuck = Math.Abs(journey.Body.X - was) < 0.02 ? stuck + 1 : 0;
            was = journey.Body.X;
            // Too high to jump: put the card away and cut stairs, as anybody would.
            Spot? dig = null;
            if (stuck > 60)
            {
                var (body, feet) = (journey.Body, (int)Math.Ceiling(journey.Body.Feet));
                var ahead = (int)Math.Floor(body.X + way * 1.3);
                Spot[] stairs = [new(ahead - way, feet - 4), new(ahead - 2 * way, feet - 4), new(ahead, feet - 2), new(ahead, feet - 3), new(ahead, feet - 4)];
                dig = stairs.Where(s => journey.TileAt(s.X, s.Row).IsSolid()).Cast<Spot?>().FirstOrDefault(s => journey.CanDig(s!.Value));
            }
            journey.Step(new Intent { Walk = way, Run = true, Card = dig is null ? which : null, Dig = dig, Jump = stuck is > 2 and < 60 || journey.Body.SpeedY < 0 }, Tick);
        }
        return ticks * Tick;
    }

    private static void Wait(Realm realm, Traveller who, double seconds)
    {
        for (var n = 0; n < seconds / Tick; n++) realm.Act(who, new Intent());
    }
}

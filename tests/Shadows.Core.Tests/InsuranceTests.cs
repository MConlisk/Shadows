using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

/// <summary>What the town's insurance agent does: an appraisal, a price, and a card that brings a lost building back.</summary>
public class InsuranceTests
{
    /// <summary>A house of somebody's own on claimed land, and them beside it or away from it.</summary>
    private sealed class Home
    {
        public readonly Realm Realm;
        public readonly Traveller Ash;
        public readonly List<Notice> Told = [];
        public readonly DimensionId Id = Any.Middle;
        public readonly int X, Floor;

        public Home()
        {
            Realm = Any.NewRealm(Id);
            X = House.LevelGround(Realm.Lands, Id);
            Floor = House.Build(Realm.Lands, Id, X);
            Realm.Lands.Change(Id, X + 11, Floor - 1, Tile.ClaimStone);
            Ash = Any.Enter(Realm, "ash");
            Assert.Equal(ClaimOutcome.Granted, Realm.Claims.Place("ash", Id, X + 11, Floor - 1));
            Realm.Told += (t, notice) => { if (t == Ash) Told.Add(notice); };
            Stand(-30);
        }

        public Building Built => Assert.Single(Realm.Lands.BuildingsIn(Id));

        public void Stand(int off = 0)
        {
            Ash.Journey.Curtain.Jump(Id, X + 9 + off);
            Ash.Journey.Body.State = new BodyState(X + 9.5 + off, Realm.Lands.At(Id, X + 9 + off).Surface, 0, 0, true, 1);
        }

        public void StandByStone() => Ash.Journey.Body.State = Ash.Journey.Body.State with { X = X + 10.5, Feet = Floor };

        /// <summary>Walks up to the agent in the town and asks for an appraisal.</summary>
        public void Ask()
        {
            var ledger = Realm.Town.Villagers.Single(v => v.Trade == Trade.Insurance);
            Ash.Journey.Curtain.Jump(Generation.Town.Dimension, ledger.X);
            Ash.Journey.Body.State = new BodyState(ledger.X + 0.5, ledger.Row, 0, 0, true, 1);
            Assert.Equal(ledger, Realm.Town.Beside(Ash.Journey.Here, Ash.Journey.Body.X, Ash.Journey.Body.Feet));
            Told.Clear();
            Realm.Talk(Ash, Trade.Insurance);
            Assert.Equal([new Notice(NoticeKind.InsuranceAsked)], Told);
        }

        /// <summary>Asked at the town, then back at the building: the assessor comes, then the salesman with a price.</summary>
        public Notice Quote()
        {
            Ask();
            Stand();
            Told.Clear();
            Realm.Step(1);
            Assert.Contains(Realm.Vendors, v => v.Kind == VendorKind.Appraiser);
            Assert.Equal([new Notice(NoticeKind.AppraisalStarted)], Told);
            Told.Clear();
            Realm.Step(Insurers.AppraiseTime + 1);
            Assert.DoesNotContain(Realm.Vendors, v => v.Kind == VendorKind.Appraiser);
            Assert.Contains(Realm.Vendors, v => v.Kind == VendorKind.Salesman);
            var quoted = Assert.Single(Told);
            Assert.Equal(NoticeKind.InsuranceQuoted, quoted.Kind);
            return quoted;
        }

        /// <summary>A round of the darkness, with nobody at the building.</summary>
        public void Round()
        {
            Stand(-30);
            Realm.DarknessKept = new DarknessState(new BlightState(Blight.Most - 1, Blight.Most - 1), 1e-9);
            Realm.Step();
            Assert.True(Realm.HurtHeart(5, "ash"));
            Realm.DarknessKept = new DarknessState(new BlightState(0, 0), 1);
            Told.Clear();
        }
    }

    [Fact]
    public void A_plan_with_a_square_or_fitting_that_cannot_be_is_refused()
    {
        var at = new Spot(10, 400);
        Assert.True(new BuildingShape([(at, Tile.Wood)], []).IsSound);
        Assert.False(new BuildingShape([(at, (Tile)250)], []).IsSound);
        var badFitting = new BuildingShape([(at, Tile.Wood)], [(at, new Fitting(31))]);
        Assert.False(badFitting.IsSound);
        var policy = new Policy("ash", Any.Middle, at, badFitting);
        Assert.False(PolicyBook.IsSound(policy));
        Assert.False(new PolicyBook().Restore(0, policy));
    }

    [Fact]
    public void Insurance_costs_one_paper_money_for_every_score_squares_and_never_nothing()
    {
        Assert.Equal([1, 1, 1, 2, 2, 3], new[] { 0, 1, 20, 21, 40, 41 }.Select(Premium.CountFor));
    }

    [Fact]
    public void The_agent_sends_an_assessor_and_a_salesman_and_paying_gives_a_card_for_the_whole_building()
    {
        var home = new Home();
        home.Ask();
        home.Stand();
        Assert.Empty(home.Realm.Vendors);
        home.Told.Clear();

        home.Realm.Step(1);
        var assessor = Assert.Single(home.Realm.Vendors, v => v.Kind == VendorKind.Appraiser);
        Assert.Equal(home.Id, assessor.Dimension);
        Assert.InRange(assessor.At.X, home.X, home.X + House.Wide - 1);
        Assert.Equal([new Notice(NoticeKind.AppraisalStarted)], home.Told);

        home.Told.Clear();
        home.Realm.Step(Insurers.AppraiseTime + 1);
        var salesman = Assert.Single(home.Realm.Vendors, v => v.Kind == VendorKind.Salesman);
        Assert.Equal(assessor.At, salesman.At);
        var quoted = Assert.Single(home.Told);
        Assert.Equal(NoticeKind.InsuranceQuoted, quoted.Kind);
        Assert.Equal(0, quoted.B);
        Assert.True(quoted.A >= 1);

        // While the salesman waits, the request and the plan so far are kept in a save.
        using (var stream = new MemoryStream())
        {
            SavedRealm.Write(stream, home.Realm);
            stream.Position = 0;
            var again = SavedRealm.Read(stream);
            var request = Assert.Single(again.Insurers.State.Requests);
            Assert.Equal((InsuranceStage.Quoted, home.Built.Corner), (request.Stage, request.At));
            Assert.NotNull(request.Shape);
            Assert.Single(again.Vendors, v => v.Kind == VendorKind.Salesman);
        }

        // Wood and stone will not do, and without the price nothing is taken and the salesman waits.
        home.Ash.Journey.Pack.Add(Tile.Wood, 5);
        home.Ash.Journey.Pack.Add(Tile.Stone, 5);
        home.Told.Clear();
        home.Realm.Insure(home.Ash);
        Assert.Equal(new Notice(NoticeKind.InsuranceLacks, A: quoted.A), Assert.Single(home.Told));
        Assert.Contains(home.Realm.Vendors, v => v.Kind == VendorKind.Salesman);
        Assert.DoesNotContain(home.Ash.Journey.Pack.List, p => p.Item.AsPolicy is not null);

        // With the paper money, the card is handed over and the price is paid.
        home.Told.Clear();
        home.Ash.Journey.Pack.Add(Good.Money, quoted.A + 2);
        home.Realm.Insure(home.Ash);
        var card = Assert.Single(home.Ash.Journey.Pack.List, p => p.Item.AsPolicy is not null);
        Assert.Equal(1, card.Count);
        Assert.Equal(new Notice(NoticeKind.Insured), Assert.Single(home.Told));
        Assert.Equal(2, home.Ash.Journey.Pack[Good.Money]);
        Assert.Equal((5, 5), (home.Ash.Journey.Pack[Tile.Wood], home.Ash.Journey.Pack[Tile.Stone]));
        Assert.DoesNotContain(home.Realm.Vendors, v => v.Kind == VendorKind.Salesman);
        Assert.Empty(home.Realm.Insurers.State.Requests);
        var policy = home.Realm.Policies[card.Item];
        Assert.NotNull(policy);
        Assert.Equal(("ash", home.Id, home.Built.Corner), (policy.Holder, policy.Dimension, policy.At));
        Assert.Equal(quoted.A, Premium.CountFor(policy.Shape.Squares.Count));
        Assert.Equal([(Good.Money, quoted.A)], policy.Fee.Select(f => (f.Item, f.Count)));
        Assert.True(Item.TryRead((ushort)card.Item.Code, out var read) && read == card.Item && read.AsPolicy == card.Item.AsPolicy);

        // The card and the plan it brings back are kept in a save.
        using (var stream = new MemoryStream())
        {
            SavedRealm.Write(stream, home.Realm);
            stream.Position = 0;
            var again = SavedRealm.Read(stream);
            var kept = again.Policies[card.Item];
            Assert.NotNull(kept);
            Assert.Equal((policy.Holder, policy.Dimension, policy.At), (kept.Holder, kept.Dimension, kept.At));
            Assert.Equal(policy.Shape.Squares, kept.Shape.Squares);
            Assert.Equal(policy.Fee.Select(f => (f.Item, f.Count)), kept.Fee.Select(f => (f.Item, f.Count)));
        }
    }

    [Fact]
    public void A_damaged_insured_building_is_put_back_as_it_was_from_the_card_at_the_claim_stone_and_the_card_is_spent()
    {
        var home = new Home();
        var quoted = home.Quote();
        home.Ash.Journey.Pack.Add(Good.Money, quoted.A);
        home.Told.Clear();
        home.Realm.Insure(home.Ash);
        var card = Assert.Single(home.Ash.Journey.Pack.List, p => p.Item.AsPolicy is not null).Item;
        var policy = home.Realm.Policies[card]!;
        var before = (Tiles: home.Realm.Edits.In(home.Id).OrderBy(e => (e.X, e.Row)).ToArray(),
            Fittings: home.Realm.Edits.FittingsIn(home.Id).OrderBy(e => (e.X, e.Row)).ToArray());

        // A visit keeps it fresh for the first round. Twice overtaken after that, it is still there, worn down.
        // Ordinary mending would cost wood and stone; the card costs nothing.
        home.Round();
        home.Round();
        home.Round();
        home.StandByStone();
        var land = home.Ash.Journey.AtStone!;
        var ordinary = Assert.Single(Mend.On(land, home.Realm.Lands));
        Assert.Equal(2, ordinary.Step);
        Assert.NotEmpty(ordinary.Needs);
        var insured = Assert.Single(Mend.On(land, home.Realm.Lands, home.Realm.Policies, "ash", home.Ash.Journey.Pack), m => m.IsInsured);
        Assert.Equal((policy.At, card, 0), (insured.At, insured.Card, insured.Step));
        Assert.Empty(insured.Needs);

        // Three more rounds and nobody would ever know it was there.
        for (var n = 0; n < 3; n++) home.Round();
        Assert.Empty(home.Realm.Lands.BuildingsIn(home.Id));
        Assert.Equal(1, home.Ash.Journey.Pack[card]);

        home.StandByStone();
        land = home.Ash.Journey.AtStone!;
        insured = Assert.Single(Mend.On(land, home.Realm.Lands, home.Realm.Policies, "ash", home.Ash.Journey.Pack), m => m.IsInsured);
        home.Told.Clear();
        home.Realm.Mend(home.Ash, insured.At);
        Assert.Equal(new Notice(NoticeKind.Rebuilt), Assert.Single(home.Told));
        Assert.Equal(0, home.Ash.Journey.Pack[card]);
        Assert.Null(home.Realm.Policies[card]);
        Assert.False(Mend.IsAnyOn(home.Ash.Journey.AtStone!, home.Realm.Lands, home.Realm.Policies, "ash", home.Ash.Journey.Pack));
        var rebuilt = Assert.Single(home.Realm.Lands.BuildingsIn(home.Id));
        Assert.Equal((0, policy.At), (rebuilt.Decay, rebuilt.Corner));
        Assert.Equal(before.Tiles, home.Realm.Edits.In(home.Id).OrderBy(e => (e.X, e.Row)).ToArray());
        Assert.Equal(before.Fittings, home.Realm.Edits.FittingsIn(home.Id).OrderBy(e => (e.X, e.Row)).ToArray());
        Assert.Empty(home.Realm.Edits.StatesIn(home.Id));
        Assert.Equal(Tile.ClaimStone, home.Realm.Lands.At(home.Id, home.X + 11)[home.Floor - 1]);
    }

    [Fact]
    public void Rebuilding_a_worn_building_keeps_its_own_machine_and_hands_nothing_back()
    {
        var home = new Home();
        var (x, row) = (home.X + 2, home.Floor - 3);
        home.Realm.Lands.Fit(home.Id, x, row, Fitting.Of(Part.WallTrack, hasWall: true));
        var platform = home.Realm.Lands.Build(MachineKind.Platform, home.Id, new Spot(x, row), [((0, 0), Tile.Platform)]);
        var quoted = home.Quote();
        home.Ash.Journey.Pack.Add(Good.Money, quoted.A);
        home.Realm.Insure(home.Ash);
        var card = Assert.Single(home.Ash.Journey.Pack.List, p => p.Item.AsPolicy is not null).Item;

        // One round goes to the visit, and the next wears the building while the machine stays where it was built.
        home.Round();
        home.Round();
        Assert.Equal(1, home.Built.Decay);
        Assert.Same(platform, Assert.Single(home.Realm.Lands.Machines.All));

        home.StandByStone();
        var land = home.Ash.Journey.AtStone!;
        var insured = Assert.Single(Mend.On(land, home.Realm.Lands, home.Realm.Policies, "ash", home.Ash.Journey.Pack), m => m.IsInsured);
        home.Told.Clear();
        home.Realm.Mend(home.Ash, insured.At);
        Assert.Equal(new Notice(NoticeKind.Rebuilt), Assert.Single(home.Told));
        Assert.Equal(0, home.Ash.Journey.Pack[Tile.Platform]);
        Assert.Same(platform, Assert.Single(home.Realm.Lands.Machines.All));
        Assert.Equal(0, home.Built.Decay);
        Assert.Equal(0, home.Ash.Journey.Pack[card]);
    }

    [Fact]
    public void If_the_building_is_gone_before_the_assessor_is_done_nothing_is_insured()
    {
        var home = new Home();
        home.Ask();
        home.Stand();
        home.Told.Clear();
        home.Realm.Step(1);
        Assert.Contains(home.Realm.Vendors, v => v.Kind == VendorKind.Appraiser);
        for (var n = 0; n < 6; n++) home.Round();
        Assert.Empty(home.Realm.Lands.BuildingsIn(home.Id));

        home.Told.Clear();
        home.Realm.Step(Insurers.AppraiseTime + 1);
        Assert.Equal(new Notice(NoticeKind.InsuranceLapsed, A: 1), Assert.Single(home.Told));
        Assert.DoesNotContain(home.Realm.Vendors, v => v.Kind == VendorKind.Salesman);
        Assert.Empty(home.Realm.Insurers.State.Requests);
        Assert.DoesNotContain(home.Ash.Journey.Pack.List, p => p.Item.AsPolicy is not null);
    }
}

using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

/// <summary>
/// A room cut out of rock, thirty squares wide and twenty high, with a builder in it who has some of everything. The
/// west end of its floor is (<see cref="West"/>, <see cref="Floor"/>), counted from the last row that is open.
/// </summary>
internal sealed class Room
{
    public const int Wide = 30, High = 20;
    public readonly Realm Realm = Any.NewRealm();
    public readonly Traveller Ash;
    public readonly int West, Floor;

    public Room()
    {
        Ash = Any.Enter(Realm, "ash");
        Any.School(Ash.Journey.Character, CharacterClass.Builder, (AttributeKind.Skill, 12), (AttributeKind.Strength, 10));
        (West, Floor) = (-10, Realm.Lands.At(Any.Middle, 0).Surface + 60);
        for (var x = West - 3; x < West + Wide + 3; x++)
            for (var row = Floor - High - 2; row <= Floor + 3; row++)
                Realm.Lands.Change(Any.Middle, x, row, x >= West && x < West + Wide && row <= Floor && row > Floor - High ? Tile.Air : Tile.Brick);
        foreach (var thing in Kit) Journey.Pack.Add(thing, thing.Weight == 1 ? 40 : 10);
        Journey.Pack.Add(Item.Cutter);
        Stand(Ash, 5);
    }

    public static readonly Item[] Kit = [Tile.Platform, Tile.Cart, Tile.Wood, Tile.Lamp, Tile.Chest, Tile.Glass, Tile.Door, Part.Wire, Part.BackWall, Part.WallTrack, Part.GroundTrack, Part.WallRotator, Part.FloorRotator, Part.WallSpinner, Part.FloorSpinner, Part.Button, Part.Detector,
        Part.Burner, Part.WindGenerator, Part.SolarPanel, Part.WaterWheel, Part.Grinder];

    public Journey Journey => Ash.Journey;
    public Lands Lands => Realm.Lands;
    public Layout Layout => Lands.LayoutOf(Any.Middle);

    /// <summary>A square by how far it is from the west end and up from the floor.</summary>
    public Spot At(int across, int up) => new(West + across, Floor - up);

    public Traveller Enter(string name, int across, CharacterClass what = CharacterClass.Fighter)
    {
        var who = Any.Enter(Realm, name);
        Any.School(who.Journey.Character, what, (AttributeKind.Strength, 10));
        Stand(who, across);
        return who;
    }

    public void Stand(Traveller who, double across, int up = 0)
    {
        who.Journey.Curtain.Jump(Any.Middle, (int)Math.Floor(West + across));
        who.Journey.Body.State = new BodyState(West + across, Floor + 1 - up, 0, 0, true, 1);
    }

    public Tile See(int across, int up) => Lands.At(Any.Middle, West + across)[Floor - up];

    /// <summary>Puts something somewhere without anyone having to walk there first.</summary>
    public void Fit(Part part, int across, int up, bool wire = false)
    {
        var at = At(across, up);
        Lands.Fit(Any.Middle, at.X, at.Row, Lands.At(Any.Middle, at.X).FittingAt(at.Row).With(part).Wire(wire));
    }

    public void Wire(int across, int up) => Lands.Fit(Any.Middle, At(across, up).X, At(across, up).Row, Lands.At(Any.Middle, At(across, up).X).FittingAt(At(across, up).Row).Wire(true));

    /// <summary>A coal burner with coal in it, for whatever wire touches it.</summary>
    public Chest Power(int across, int up, int coal = 50)
    {
        Fit(Part.Burner, across, up);
        var burner = Realm.Chests.In(Any.Middle, At(across, up), StoreKind.Burner);
        if (coal > 0) burner.Add(Tile.Coal, coal);
        return burner;
    }

    /// <summary>Coal for a cart to run on.</summary>
    public Chest Fuel(Machine cart, int coal = 50)
    {
        var fuel = Realm.Chests.On(cart, (0, 0), cart.Motion.At);
        fuel.Add(Tile.Coal, coal);
        return fuel;
    }

    /// <summary>Has the builder put something down, wherever that is, and says whether it is there now.</summary>
    public bool Put(Item item, int across, int up, bool isApart = false)
    {
        var (was, at) = ((Journey.Body.State, Journey.Curtain.State), At(across, up));
        foreach (var (x, u) in new[] { (across - 3, up), (across + 3, up), (across - 2, up + 3), (across + 2, up + 3), (across - 2, up - 3), (across, up + 4), (across, up - 5) })
        {
            Journey.Body.State = new BodyState(West + x + 0.5, Floor + 1 - u, 0, 0, false, 1);
            Journey.Step(new Intent { Holding = item }, Journey.Tick / 1000);
            if (!Journey.CanPlace(at, item, isApart)) continue;
            var before = Journey.Pack[item == Item.Cutter ? Part.Wire : item];
            Journey.Step(new Intent { Holding = item, Place = at, Down = isApart }, Journey.Tick / 1000);
            Journey.Correct(was.Item1, was.Item2);
            return Journey.Pack[item == Item.Cutter ? Part.Wire : item] == before - 1;
        }
        Journey.Correct(was.Item1, was.Item2);
        return false;
    }

    public void Run(double seconds, params ReadOnlySpan<(Traveller Who, Intent Want)> doing)
    {
        for (var n = 0; n < seconds * 60; n++)
        {
            foreach (var t in Realm.Here.ToArray())
            {
                var want = new Intent();
                foreach (var (who, wants) in doing) if (who == t) want = wants;
                Realm.Act(t, want);
            }
            Realm.Step(Journey.Tick);
        }
    }

    public Machine Only => Assert.Single(Lands.Machines.All);

    /// <summary>A platform three wide on a track from the floor to twelve up, with a button at the bottom and at the top, and power for it.</summary>
    public Machine Elevator()
    {
        for (var up = 0; up <= 12; up++) Fit(Part.WallTrack, 10, up, wire: up is 0 or 12);
        foreach (var up in new[] { 0, 12 })
        {
            for (var across = 11; across < 14; across++) Wire(across, up);
            Fit(Part.Button, 14, up, wire: true);
        }
        Power(15, 0);
        Assert.True(Put(Tile.Platform, 10, 0) && Put(Tile.Platform, 9, 0) && Put(Tile.Platform, 11, 0));
        return Only;
    }

    /// <summary>Everything there is of one kind, wherever it has got to.</summary>
    public long All(Item item)
    {
        var total = Any.Lying(Realm, item) + Realm.Here.Sum(t => (long)t.Journey.Pack[item]);
        if (item.AsTile is { } tile)
            return total + Lands.Machines.All.Sum(m => m.Pieces.Values.Count(t => t == tile)) + (from x in Enumerable.Range(West - 3, Wide + 6)
                                                                                                     from row in Enumerable.Range(Floor - High - 2, High + 6)
                                                                                                     where Realm.Edits.At(Any.Middle, x, row) is { } there && there.Yield() == tile
                                                                                                     select 1).Count();
        foreach (var (_, _, fitting) in Realm.Edits.FittingsIn(Any.Middle))
            total += item == Part.Wire ? fitting.HasWire ? 1 : 0 : item == Part.BackWall ? fitting.HasWall ? 1 : 0 : item.AsPart is { } part && fitting.Part.Yield() == part ? 1 : 0;
        return total;
    }
}

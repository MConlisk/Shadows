using Microsoft.Xna.Framework.Input;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Look;

namespace Shadows.Game.Hands;

/// <summary>What is on the player's mind besides walking, which decides what the keys mean.</summary>
internal enum Busy
{
    No, Talking, Typing,
    /// <summary>Looking at something that hides the world.</summary>
    Away,
    /// <summary>Choosing things in a panel, at a bench or in a chest.</summary>
    Choosing,
}

/// <summary>What is in hand. With nothing in it, a hand is for digging, or it is a fist.</summary>
internal readonly record struct Grip(Item Item, bool Fights)
{
    /// <summary>Digs with the best tool there is for whatever is dug.</summary>
    public static readonly Grip Empty = default;
    public static readonly Grip Fists = new(default, true);

    public static Grip On(Item item) => new(item, Weapon.Is(item));
}

/// <summary>Turns keys and mouse into what the player wants. The rules never see a key.</summary>
internal sealed class Controls(Input input)
{
    /// <summary>The empty place that was last reached for, if it was one.</summary>
    private int _empty = Belt.UsualRow * Belt.Across;
    private Grip _before;

    public Dial Dial { get; private set; } = Dial.Grass;
    /// <summary>Which row of the belt the keys reach just now.</summary>
    public int Row { get; private set; } = Belt.UsualRow;
    public Grip Held { get; private set; }
    public Spot? Aim { get; private set; }

    public Intent Read(View view, Busy busy, Journey journey, Belt belt)
    {
        Keep(journey, belt);
        Aim = input.Active && busy is Busy.No or Busy.Talking ? view.SpotAt(input.Mouse) : null;
        Row = Belt.UsualRow;
        if (busy is Busy.Typing or Busy.Away) return new Intent();

        Row = input.Row;
        if (input.Tapped(Keys.Q)) Dial = Next(-1);
        if (input.Tapped(Keys.E)) Dial = Next(1);
        if (busy is Busy.No && input.TappedPlace is { } place) Reach(belt, place);
        if (input.Tapped(Keys.X)) Hold(NextWeapon(journey));
        if (input.Tapped(Keys.C)) Hold(Held.Item == Tile.ClaimStone ? _before : Grip.On(Tile.ClaimStone));
        if (input.Wheel != 0) Roll(belt, -input.Wheel);

        // Arrow keys choose things while that is what they are for.
        var arrows = busy != Busy.Choosing;
        // Wire goes on with the left button and off with the right. Everything else is the other way about.
        var isWiring = Held.Item == Item.Cutter;
        var turn = (input.Down(Keys.R) ? 1 : 0) - (input.Down(Keys.F) ? 1 : 0);
        return new Intent
        {
            Walk = (input.Down(Keys.D) || (arrows && input.Down(Keys.Right)) ? 1 : 0) - (input.Down(Keys.A) || (arrows && input.Down(Keys.Left)) ? 1 : 0),
            Run = input.Down(Keys.LeftShift, Keys.RightShift) && arrows,
            Jump = input.Down(Keys.Space, Keys.W) || (arrows && input.Down(Keys.Up)),
            Down = input.Down(Keys.S) || (arrows && input.Down(Keys.Down)),
            Turning = turn == 0 ? null : new Turning(Dial, turn),
            Dig = (isWiring ? input.Right : input.Left) && !Held.Fights ? Aim : null,
            Strike = input.Left && Held.Fights ? Aim : null,
            // You lay a row of squares by holding the button, but set the claim stone down once.
            Place = (isWiring ? input.Left : input.Right) && !Held.Fights && (input.RightClicked || Held.Item != Tile.ClaimStone) ? Aim : null,
            Holding = Held.Item,
        };
    }

    /// <summary>Which place in the row in reach is in hand, if any is.</summary>
    public int? PlaceInHand(Belt belt)
    {
        if (!Held.Item.IsNothing) return belt.PlaceOf(Held.Item) is { } place && place / Belt.Across == Row ? place : null;
        // Any empty place is as good as another for empty hands.
        return Held.Fights ? null : EmptyPlace(belt);
    }

    private int? EmptyPlace(Belt belt) =>
        _empty / Belt.Across == Row && belt[_empty].IsNothing ? _empty : Enumerable.Range(Row * Belt.Across, Belt.Across).Where(p => belt[p].IsNothing).Cast<int?>().FirstOrDefault();

    /// <summary>Lets go of what isn't there any more. A thing that has run out stays in hand, for when there is more of it.</summary>
    private void Keep(Journey journey, Belt belt)
    {
        var weapons = Weapons(journey);
        // It may just have been bettered, too, and have handed on its place.
        if (Held.Fights && !weapons.Contains(Held) && (Held.Item.IsNothing || journey.Has(Held.Item) == 0 || belt.PlaceOf(Held.Item) is null)) Held = weapons.FirstOrDefault(w => w.Item.AsGear?.Gear == Held.Item.AsGear?.Gear, weapons[0]);
        if (IsGone(Held)) Held = Grip.Empty;
        if (IsGone(_before)) _before = Grip.Empty;

        bool IsGone(Grip grip) => !grip.Fights && !grip.Item.IsNothing && journey.Has(grip.Item) == 0 && belt.PlaceOf(grip.Item) is null && grip.Item != Tile.ClaimStone;
    }

    /// <summary>Takes out what a place is for. What is out already is put away again.</summary>
    private void Reach(Belt belt, int place)
    {
        var grip = Grip.On(belt[place]);
        if (belt[place].IsNothing) _empty = place;
        Hold(grip == Held ? Grip.Empty : grip);
    }

    /// <summary>On to the next thing in the row in reach, and once each time round to empty hands, if there is a place for them.</summary>
    private void Roll(Belt belt, int way)
    {
        var (at, hands) = (PlaceInHand(belt), EmptyPlace(belt));
        var stops = Enumerable.Range(Row * Belt.Across, Belt.Across).Where(p => !belt[p].IsNothing || p == hands).ToArray();
        var now = Array.IndexOf(stops, at ?? -1);
        var next = stops[now < 0 ? way > 0 ? 0 : stops.Length - 1 : (now + way + stops.Length) % stops.Length];
        if (next != at) Reach(belt, next);
    }

    /// <summary>The best of each kind of weapon they can use, or fists.</summary>
    private static Grip[] Weapons(Journey journey) =>
        [.. new[] { Gear.Sword, Gear.Spear }.Where(g => journey.Best(g) is not null).Select(g => Grip.On(new Item(g, journey.Best(g)!.Value))).DefaultIfEmpty(Grip.Fists)];

    /// <summary>Out come the weapons, one after another, and then away again for whatever was in hand before.</summary>
    private Grip NextWeapon(Journey journey)
    {
        var weapons = Weapons(journey);
        var next = Held.Fights ? Array.FindIndex(weapons, w => w.Item.AsGear?.Gear == Held.Item.AsGear?.Gear) + 1 : 0;
        return next < weapons.Length ? weapons[next] : _before;
    }

    private void Hold(Grip grip)
    {
        if (grip == Held) return;
        if (!Held.Fights && Held.Item != Tile.ClaimStone) _before = Held;
        Held = grip;
    }

    private Dial Next(int way) => (Dial)(((int)Dial + way + DimensionId.Dials) % DimensionId.Dials);
}

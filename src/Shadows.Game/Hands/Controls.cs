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
    /// <summary>Going through their cards.</summary>
    Flipping,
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
    /// <summary>The dimension ahead when they chose what is in mind, so that one turn and no more is walked for it.</summary>
    private DimensionId _chosenFrom;
    /// <summary>Whether everything in sight was one dimension the last time they were looked at.</summary>
    private bool _wasWhole;

    /// <summary>What they have in mind, which turns once as they walk, until a new dimension is all they can see.</summary>
    public Dial Dial { get; private set; } = Dial.Grass;
    /// <summary>They have chosen something in mind, and it has not yet fully come into view.</summary>
    public bool IsWalkingShadow { get; private set; }
    /// <summary>Which row of the belt the keys reach just now.</summary>
    public int Row { get; private set; } = Belt.UsualRow;
    public Grip Held { get; private set; }
    /// <summary>The card held up in place of that, by its place in the deck, if there is one.</summary>
    public int? Card { get; private set; }
    public Spot? Aim { get; private set; }

    /// <summary>Holds up a card, or with none, puts away whichever is.</summary>
    public void HoldUp(int? card)
    {
        Card = card;
        // A card is another way through shadow, so what was in mind is let go.
        if (card is not null) IsWalkingShadow = false;
    }

    public Intent Read(View view, Busy busy, Journey journey, Belt belt)
    {
        Keep(journey, belt);
        var whole = journey.Curtain.IsWhole;
        // Shadow lets go of a choice once its notch has turned and the new dimension fills the view, or when they fall.
        // A newer choice made while the last one is still coming into view is kept, and walks its own notch.
        if (journey.Fallen > 0 || (IsWalkingShadow && whole && !_wasWhole && journey.Curtain.Heading != _chosenFrom)) IsWalkingShadow = false;
        _wasWhole = whole;
        // A hand comes free of a card as soon as it is wanted for anything else.
        if (journey.Fallen > 0 || journey.Deck[Card] is null || (busy is Busy.No && input.Tapped(Keys.R))) Card = null;
        Row = Belt.UsualRow;
        if (busy is Busy.Typing or Busy.Away) return new Intent();

        Row = input.Row;
        if (busy != Busy.Flipping)
        {
            if (input.Tapped(Keys.Q)) Choose(Next(-1), journey);
            if (input.Tapped(Keys.E)) Choose(Next(1), journey);
            if (busy is Busy.No && input.TappedPlace is { } place) Reach(belt, place);
            if (input.Tapped(Keys.X)) Hold(NextWeapon(journey));
            if (input.Tapped(Keys.C)) Hold(Held.Item == Tile.ClaimStone && Card is null ? _before : Grip.On(Tile.ClaimStone));
            if (input.Wheel != 0) Roll(belt, -input.Wheel);
        }
        Aim = input.Active && busy is Busy.No or Busy.Talking && Card is null ? view.SpotAt(input.Mouse) : null;

        // Arrow keys choose things while that is what they are for.
        var arrows = busy is not (Busy.Choosing or Busy.Flipping);
        // Wire goes on with the left button and off with the right. Everything else is the other way about.
        var isWiring = Held.Item == Item.Cutter;
        // One notch of what is in mind is walked for each choice, and then shadow leaves the walker be as the world catches up.
        var isTurning = IsWalkingShadow && journey.Curtain.Heading == _chosenFrom;
        return new Intent
        {
            Walk = (input.Down(Keys.D) || (arrows && input.Down(Keys.Right)) ? 1 : 0) - (input.Down(Keys.A) || (arrows && input.Down(Keys.Left)) ? 1 : 0),
            Run = input.Down(Keys.LeftShift, Keys.RightShift) && arrows,
            Jump = input.Down(Keys.Space, Keys.W) || (arrows && input.Down(Keys.Up)),
            Down = input.Down(Keys.S) || (arrows && input.Down(Keys.Down)),
            Turning = isTurning ? Dial : null,
            Dig = (isWiring ? input.Right : input.Left) && !Held.Fights ? Aim : null,
            Strike = input.Left && Held.Fights ? Aim : null,
            // You lay a row of squares by holding the button, but set the claim stone down once.
            Place = (isWiring ? input.Left : input.Right) && !Held.Fights && (input.RightClicked || Held.Item != Tile.ClaimStone) ? Aim : null,
            Holding = Held.Item,
            Card = Card,
        };
    }

    /// <summary>Which place in the row in reach is in hand, if any is.</summary>
    public int? PlaceInHand(Belt belt)
    {
        if (Card is not null) return null;
        if (!Held.Item.IsNothing) return belt.PlaceOf(Held.Item) is { } place && place / Belt.Across == Row ? place : null;
        // Any empty place is as good as another for empty hands.
        return Held.Fights ? null : EmptyPlace(belt);
    }

    private int? EmptyPlace(Belt belt)
    {
        if (_empty / Belt.Across == Row && belt[_empty].IsNothing) return _empty;
        for (var place = Row * Belt.Across; place < (Row + 1) * Belt.Across; place++) if (belt[place].IsNothing) return place;
        return null;
    }

    /// <summary>Lets go of what isn't there any more. A thing that has run out stays in hand, for when there is more of it.</summary>
    private void Keep(Journey journey, Belt belt)
    {
        Span<Grip> into = stackalloc Grip[2];
        var count = Weapons(journey, into);
        var weapons = into[..count];
        // It may just have been bettered, too, and have handed on its place.
        var isHeld = false;
        foreach (var weapon in weapons) if (weapon == Held) { isHeld = true; break; }
        if (Held.Fights && !isHeld && (Held.Item.IsNothing || journey.Has(Held.Item) == 0 || belt.PlaceOf(Held.Item) is null))
        {
            var wanted = Held;
            Held = weapons[0];
            foreach (var weapon in weapons) if (weapon.Item.AsGear?.Gear == wanted.Item.AsGear?.Gear) { Held = weapon; break; }
        }
        if (IsGone(Held)) Held = Grip.Empty;
        if (IsGone(_before)) _before = Grip.Empty;

        bool IsGone(Grip grip) => !grip.Fights && !grip.Item.IsNothing && journey.Has(grip.Item) == 0 && belt.PlaceOf(grip.Item) is null && grip.Item != Tile.ClaimStone;
    }

    /// <summary>Takes out what a place is for. What is out already is put away again.</summary>
    private void Reach(Belt belt, int place)
    {
        var grip = Grip.On(belt[place]);
        if (belt[place].IsNothing) _empty = place;
        Hold(grip == Held && Card is null ? Grip.Empty : grip);
    }

    /// <summary>On to the next thing in the row in reach, and once each time round to empty hands, if there is a place for them.</summary>
    private void Roll(Belt belt, int way)
    {
        var (at, hands) = (PlaceInHand(belt), EmptyPlace(belt));
        Span<int> stops = stackalloc int[Belt.Across];
        var count = 0;
        var first = Row * Belt.Across;
        for (var place = first; place < first + Belt.Across; place++) if (!belt[place].IsNothing || place == hands) stops[count++] = place;
        var wanted = at ?? -1;
        var now = -1;
        for (var n = 0; n < count; n++) if (stops[n] == wanted) { now = n; break; }
        var next = stops[now < 0 ? way > 0 ? 0 : count - 1 : (now + way + count) % count];
        if (next != at) Reach(belt, next);
    }

    /// <summary>The best of each kind of weapon they can use, or fists.</summary>
    private static int Weapons(Journey journey, Span<Grip> into)
    {
        var count = 0;
        if (journey.Best(Gear.Sword) is { } sword) into[count++] = Grip.On(new Item(Gear.Sword, sword));
        if (journey.Best(Gear.Spear) is { } spear) into[count++] = Grip.On(new Item(Gear.Spear, spear));
        if (count == 0) into[count++] = Grip.Fists;
        return count;
    }

    /// <summary>Out come the weapons, one after another, and then away again for whatever was in hand before.</summary>
    private Grip NextWeapon(Journey journey)
    {
        Span<Grip> into = stackalloc Grip[2];
        var count = Weapons(journey, into);
        if (Card is not null) return Held.Fights ? Held : into[0];
        var next = 0;
        if (Held.Fights)
        {
            var wanted = Held.Item.AsGear?.Gear;
            for (var n = 0; n < count; n++) if (into[n].Item.AsGear?.Gear == wanted) { next = n + 1; break; }
        }
        return next < count ? into[next] : _before;
    }

    private void Hold(Grip grip)
    {
        Card = null;
        if (grip == Held) return;
        if (!Held.Fights && Held.Item != Tile.ClaimStone) _before = Held;
        Held = grip;
    }

    /// <summary>Takes something in mind. It turns once as they walk, and then shadow leaves them be until they choose again.</summary>
    private void Choose(Dial dial, Journey journey)
    {
        Dial = dial;
        if (Card is not null || journey.Fallen > 0) return;
        IsWalkingShadow = true;
        _chosenFrom = journey.Curtain.Heading;
    }

    private Dial Next(int way) => (Dial)(((int)Dial + way + DimensionId.Dials) % DimensionId.Dials);
}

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

/// <summary>One place on the belt. With nothing in it, it is for digging or for fists.</summary>
internal readonly record struct Slot(Item Item, bool Fights)
{
    /// <summary>Digs with the best tool there is for whatever is dug.</summary>
    public static readonly Slot Tools = new(default, false);
    public static readonly Slot Fists = new(default, true);
}

/// <summary>Turns keys and mouse into what the player wants. The rules never see a key.</summary>
internal sealed class Controls(Input input)
{
    /// <summary>Kinds of block kept on the belt before any that have run out are taken off it.</summary>
    private const int Roomy = 14;

    // In the order they were first picked up, and kept there when they run out, so a number goes on meaning the same thing.
    private readonly List<Item> _blocks = [];
    private Slot _before = Slot.Tools;

    public Dial Dial { get; private set; } = Dial.Grass;
    public IReadOnlyList<Slot> Belt { get; private set; } = [Slot.Tools];
    public Slot Held { get; private set; } = Slot.Tools;
    public Spot? Aim { get; private set; }

    public Intent Read(View view, Busy busy, Journey journey)
    {
        Fill(journey);
        Aim = input.Active && busy is Busy.No or Busy.Talking ? view.SpotAt(input.Mouse) : null;
        if (busy is Busy.Typing or Busy.Away) return new Intent();

        if (input.Tapped(Keys.Q)) Dial = Next(-1);
        if (input.Tapped(Keys.E)) Dial = Next(1);
        if (busy is Busy.No) for (var n = 0; n < Math.Min(9, Belt.Count); n++) if (input.Tapped(Keys.D1 + n)) Hold(Belt[n]);
        if (input.Tapped(Keys.X)) Hold(NextWeapon());
        if (input.Tapped(Keys.C)) Hold(Held.Item == Tile.ClaimStone ? _before : Belt[^1]);
        if (input.Wheel != 0) Hold(Belt[(At(Held) - input.Wheel + Belt.Count) % Belt.Count]);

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

    public int At(Slot slot) => Math.Max(0, Belt.ToList().IndexOf(slot));

    private void Fill(Journey journey)
    {
        var pack = journey.Pack;
        // Coal and crystal can be built with, but they are worth more at a bench.
        foreach (var item in pack.Counts.Keys)
            if (IsForBelt(item, journey.Character) && !_blocks.Contains(item)) _blocks.Add(item);
        // A bench or a chest is set down once, and then it is off your hands. So is a part, but for what there is always more to lay of.
        _blocks.RemoveAll(b => pack[b] == 0 && b != Held.Item && (b.AsTile?.IsFurniture() == true || b.AsPart is { } part && !part.IsTrack() && part != Part.BackWall));
        while (_blocks.Count > Roomy && _blocks.FindIndex(b => pack[b] == 0 && b != Held.Item) is >= 0 and var gone) _blocks.RemoveAt(gone);

        var weapons = new[] { Gear.Sword, Gear.Spear }.Where(g => journey.Best(g) is not null).Select(g => new Slot(new Item(g, journey.Best(g)!.Value), true)).DefaultIfEmpty(Slot.Fists).ToArray();
        // Wire has no place of its own: it is laid with the cutter.
        Slot[] cutter = pack[Item.Cutter] > 0 && journey.Character.IsBuilder ? [new(Item.Cutter, false)] : [];
        Belt = [Slot.Tools, .. weapons, .. cutter, .. _blocks.Select(b => new Slot(b, false)), new Slot(Tile.ClaimStone, false)];
        // The weapon in hand may just have been bettered, or lost.
        if (!Belt.Contains(Held)) Held = !Held.Fights ? Slot.Tools : weapons.FirstOrDefault(w => w.Item.AsGear?.Gear == Held.Item.AsGear?.Gear, weapons[0]);
        if (!Belt.Contains(_before)) _before = Slot.Tools;
    }

    private static bool IsForBelt(Item item, Character who) => item switch
    {
        { AsTile: { } tile } => tile.IsPlaceable() && tile is not (Tile.Coal or Tile.Crystal) && (who.IsBuilder || tile is not (Tile.Platform or Tile.Cart)),
        { AsPart: { } part } => part != Part.Wire && (who.IsBuilder || !part.IsForBuilders()),
        _ => false,
    };

    /// <summary>Out come the weapons, one after another, and then away again for whatever was in hand before.</summary>
    private Slot NextWeapon()
    {
        var next = Belt.Skip(Held.Fights ? At(Held) + 1 : 0).FirstOrDefault(s => s.Fights);
        return next.Fights ? next : _before;
    }

    private void Hold(Slot slot)
    {
        if (slot == Held) return;
        if (!Held.Fights && Held.Item != Tile.ClaimStone) _before = Held;
        Held = slot;
    }

    private Dial Next(int way) => (Dial)(((int)Dial + way + DimensionId.Dials) % DimensionId.Dials);
}

using Microsoft.Xna.Framework.Input;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Look;

namespace Shadows.Game.Hands;

/// <summary>What is on the player's mind besides walking, which decides what the keys mean.</summary>
internal enum Busy { No, Talking, Typing }

/// <summary>Turns keys and mouse into what the player wants. The rules never see a key.</summary>
internal sealed class Controls(Input input)
{
    /// <summary>What isn't a tile is the blade.</summary>
    public const Tile Blade = Tile.Air;

    public static Tile[] Belt { get; } =
        [Blade, Tile.Dirt, Tile.Sand, Tile.Stone, Tile.Deepstone, Tile.Wood, Tile.Lamp, Tile.Copper, Tile.Iron, Tile.Silver, Tile.Gold, Tile.ClaimStone];

    private int _heldBefore = 1;

    public Dial Dial { get; private set; } = Dial.Grass;
    public int Held { get; private set; }
    public Spot? Aim { get; private set; }

    public Intent Read(View view, Busy busy)
    {
        Aim = input.Active && busy != Busy.Typing ? view.SpotAt(input.Mouse) : null;
        if (busy == Busy.Typing) return new Intent();

        if (input.Tapped(Keys.Q)) Dial = Next(-1);
        if (input.Tapped(Keys.E)) Dial = Next(1);
        if (busy == Busy.No) for (var n = 0; n < 9; n++) if (input.Tapped(Keys.D1 + n)) Hold(n);
        // X draws the blade and C takes out the claim stone, and each puts it away again for whatever was in hand before.
        if (input.Tapped(Keys.X)) Hold(Belt[Held] == Blade ? _heldBefore : 0);
        if (input.Tapped(Keys.C)) Hold(Belt[Held] == Tile.ClaimStone ? _heldBefore : Belt.Length - 1);
        if (input.Wheel != 0) Hold((Held - input.Wheel + Belt.Length) % Belt.Length);

        var held = Belt[Held];
        var turn = (input.Down(Keys.R) ? 1 : 0) - (input.Down(Keys.F) ? 1 : 0);
        return new Intent
        {
            Walk = (input.Down(Keys.D, Keys.Right) ? 1 : 0) - (input.Down(Keys.A, Keys.Left) ? 1 : 0),
            Run = input.Down(Keys.LeftShift, Keys.RightShift),
            Jump = input.Down(Keys.Space, Keys.W, Keys.Up),
            Turning = turn == 0 ? null : new Turning(Dial, turn),
            Dig = input.Left && held != Blade ? Aim : null,
            Strike = input.Left && held == Blade ? Aim : null,
            // You lay a row of squares by holding the button, but set the claim stone down once.
            Place = input.Right && held != Blade && (input.RightClicked || held != Tile.ClaimStone) ? Aim : null,
            Holding = held,
        };
    }

    private void Hold(int slot)
    {
        if (slot != Held) (Held, _heldBefore) = (slot, Held);
    }

    private Dial Next(int way) => (Dial)(((int)Dial + way + DimensionId.Dials) % DimensionId.Dials);
}

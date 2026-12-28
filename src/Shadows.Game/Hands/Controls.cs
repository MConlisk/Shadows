using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Look;

namespace Shadows.Game.Hands;

/// <summary>Turns keys and mouse into what the player wants. The rules never see a key.</summary>
internal sealed class Controls
{
    private const double GiveUpAfter = 1.6;

    private readonly HashSet<Keys> _struck = [];
    private readonly HashSet<Keys> _tapped = [];
    private KeyboardState _keys, _before;
    private MouseState _mouse, _mouseBefore;
    private double _claimHeld;

    /// <summary>
    /// Looking at the keyboard once a frame misses any tap that starts and ends between two looks, so taps are
    /// collected as the window reports them.
    /// </summary>
    public Controls(GameWindow window) => window.KeyDown += (_, e) => _struck.Add(e.Key);

    public static Tile[] Belt { get; } = [Tile.Dirt, Tile.Sand, Tile.Stone, Tile.Deepstone, Tile.Wood, Tile.Copper, Tile.Iron, Tile.Silver, Tile.Gold];

    public Dial Dial { get; private set; } = Dial.Grass;
    public int Held { get; private set; }
    public Spot? Aim { get; private set; }
    public bool Leave => Tapped(Keys.Escape);
    public bool FullScreen => Tapped(Keys.F11);
    public bool ToggleHelp => Tapped(Keys.H);
    public bool ToggleStrangers => Tapped(Keys.T);
    public bool ToggleSpeed => Tapped(Keys.F3);
    /// <summary>A tap, known only once the key comes back up.</summary>
    public bool Claim { get; private set; }
    /// <summary>A long hold.</summary>
    public bool GiveUp { get; private set; }

    public Intent Read(View view, bool active, double dt)
    {
        (_before, _mouseBefore) = (_keys, _mouse);
        (_keys, _mouse) = active ? (Keyboard.GetState(), Mouse.GetState()) : (default, default);
        _tapped.Clear();
        foreach (var key in _struck) if (!_before.IsKeyDown(key)) _tapped.Add(key); // Not the repeats of a key held down.
        _struck.Clear();

        if (Tapped(Keys.Q)) Dial = Next(-1);
        if (Tapped(Keys.E)) Dial = Next(1);
        for (var n = 0; n < Belt.Length; n++) if (Tapped(Keys.D1 + n)) Held = n;
        var wheel = Math.Sign(_mouse.ScrollWheelValue - _mouseBefore.ScrollWheelValue);
        if (active && wheel != 0 && _mouseBefore != default) Held = (Held - wheel + Belt.Length) % Belt.Length;

        var held = _claimHeld;
        _claimHeld = _keys.IsKeyDown(Keys.C) ? held + dt : 0;
        Claim = _claimHeld == 0 && (held is > 0 and < GiveUpAfter || (held == 0 && Tapped(Keys.C)));
        GiveUp = held < GiveUpAfter && _claimHeld >= GiveUpAfter;

        Aim = active ? view.SpotAt(new Point(_mouse.X, _mouse.Y)) : null;
        var turn = (Down(Keys.R) ? 1 : 0) - (Down(Keys.F) ? 1 : 0);
        return new Intent
        {
            Walk = (Down(Keys.D, Keys.Right) ? 1 : 0) - (Down(Keys.A, Keys.Left) ? 1 : 0),
            Run = Down(Keys.LeftShift, Keys.RightShift),
            Jump = Down(Keys.Space, Keys.W, Keys.Up),
            Turning = turn == 0 ? null : new Turning(Dial, turn),
            Dig = _mouse.LeftButton == ButtonState.Pressed ? Aim : null,
            Place = _mouse.RightButton == ButtonState.Pressed ? Aim : null,
            Holding = Belt[Held],
        };
    }

    private Dial Next(int way) => (Dial)(((int)Dial + way + DimensionId.Dials) % DimensionId.Dials);
    private bool Tapped(Keys key) => _tapped.Contains(key);
    private bool Down(Keys key, Keys orKey = Keys.None, Keys orThis = Keys.None) =>
        _keys.IsKeyDown(key) || (orKey != Keys.None && _keys.IsKeyDown(orKey)) || (orThis != Keys.None && _keys.IsKeyDown(orThis));
}

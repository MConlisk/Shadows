using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Shadows.Game.Hands;

/// <summary>The keyboard and mouse as they are this moment, and what has been pressed since the last one.</summary>
internal sealed class Input
{
    private readonly HashSet<Keys> _struck = [];
    private readonly HashSet<Keys> _tapped = [];
    private readonly StringBuilder _typing = new();
    private KeyboardState _keys, _before;
    private MouseState _mouse, _mouseBefore;

    /// <summary>
    /// Looking at the keyboard once a frame misses any tap that starts and ends between two looks, so taps are
    /// collected as the window reports them.
    /// </summary>
    public Input(GameWindow window)
    {
        window.KeyDown += (_, e) => _struck.Add(e.Key);
        window.TextInput += (_, e) => _typing.Append(e.Character);
    }

    public bool Active { get; private set; }
    /// <summary>Letters typed since last time, with a backspace as '\b'.</summary>
    public string Typed { get; private set; } = "";
    public Point Mouse => new(_mouse.X, _mouse.Y);
    public bool MouseMoved => Mouse != new Point(_mouseBefore.X, _mouseBefore.Y);
    public bool Left => _mouse.LeftButton == ButtonState.Pressed;
    public bool Right => _mouse.RightButton == ButtonState.Pressed;
    public bool LeftClicked => Left && _mouseBefore.LeftButton == ButtonState.Released;
    public bool RightClicked => Right && _mouseBefore.RightButton == ButtonState.Released;
    /// <summary>1, -1 or 0: which way the wheel went.</summary>
    public int Wheel => Active && _mouseBefore != default ? Math.Sign(_mouse.ScrollWheelValue - _mouseBefore.ScrollWheelValue) : 0;

    public void Look(bool active)
    {
        Active = active;
        (_before, _mouseBefore) = (_keys, _mouse);
        (_keys, _mouse) = active ? (Keyboard.GetState(), Microsoft.Xna.Framework.Input.Mouse.GetState()) : (default, default);
        _tapped.Clear();
        foreach (var key in _struck) if (!_before.IsKeyDown(key)) _tapped.Add(key); // Not the repeats of a key held down.
        _struck.Clear();
        Typed = _typing.ToString();
        _typing.Clear();
    }

    public bool Tapped(Keys key) => _tapped.Contains(key);

    public bool Down(params ReadOnlySpan<Keys> any)
    {
        foreach (var key in any) if (_keys.IsKeyDown(key)) return true;
        return false;
    }
}

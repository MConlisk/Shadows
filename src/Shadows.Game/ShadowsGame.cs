using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Game.Look;
using Shadows.Game.Screens;
using Shadows.Net;

namespace Shadows.Game;

/// <summary>The window, and whichever screen is in it.</summary>
internal sealed class ShadowsGame : Microsoft.Xna.Framework.Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly Profile _profile;
    private readonly StopRequest _stop;
    private readonly Func<Shell, IScreen> _first;
    private readonly Hands.Input _input;
    /// <summary>The most time that is made up for after a delay, and the least there is from one picture to the next, both in seconds.</summary>
    private const double Longest = 0.25, Shortest = 1 / 300.0;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    /// <summary>Time that has passed since the last tick of the world, and since the last picture.</summary>
    private double _over, _passed;
    private readonly bool _isWhole;
    private Stage? _stage;
    private IScreen? _screen;

    /// <param name="isWindowed">In a window, whatever they had last time.</param>
    public ShadowsGame(Profile profile, StopRequest stop, Func<Shell, IScreen> first, bool isWindowed)
    {
        (_profile, _stop, _first) = (profile, stop, first);
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720, HardwareModeSwitch = false };
        _isWhole = !isWindowed && !profile.IsWindowed;
        _input = new Hands.Input(Window);
        // A picture whenever the screen is ready for one, however often that is, even with the window behind another.
        (IsFixedTimeStep, InactiveSleepTime) = (false, TimeSpan.Zero);
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Shadows";
    }

    protected override void Initialize()
    {
        // How big the screen is can't be told any sooner than this.
        if (_isWhole)
        {
            Fill(true);
            _graphics.ApplyChanges();
        }
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _stage = new Stage(GraphicsDevice);
        _stage.Set();
        _screen = _first(new Shell(_stage, _input, _profile));
    }

    protected override void Update(GameTime gameTime)
    {
        if (_stop.IsAsked) Exit();
        // A screen that doesn't wait for anything would have the computer draw as fast as it can.
        while (_clock.Elapsed.TotalSeconds < Shortest) Thread.Sleep(1);
        _passed = Math.Min(Longest, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        // The world goes on in ticks that are all as long as each other, on this computer and on the host alike.
        for (_over += _passed; _over >= Journey.Tick; _over -= Journey.Tick) Step();
        base.Update(gameTime);
    }

    private void Step()
    {
        _input.Look(IsActive);
        if (_input.Tapped(Keys.F11)) ToggleFullScreen();
        if (_screen is not { } screen) return;
        var next = screen.Step();
        if (next == screen) return;
        screen.Dispose();
        _screen = next;
        if (next is null) Exit();
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_stage is not null && _screen is not null)
        {
            _stage.Set();
            _screen.Draw(_passed, _over / Journey.Tick);
        }
        base.Draw(gameTime);
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        // Closing the window saves too.
        _screen?.Dispose();
        _screen = null;
        base.OnExiting(sender, args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _screen?.Dispose();
            _stage?.Dispose();
            _graphics.Dispose();
        }
        base.Dispose(disposing);
    }

    private void ToggleFullScreen()
    {
        Fill(!_graphics.IsFullScreen);
        _graphics.ApplyChanges();
        _profile.RememberWindow(!_graphics.IsFullScreen);
    }

    /// <summary>Has the game take up all of the screen, or only a window on it.</summary>
    private void Fill(bool isWhole)
    {
        var screen = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = isWhole ? (screen.Width, screen.Height) : (1280, 720);
        _graphics.IsFullScreen = isWhole;
    }
}

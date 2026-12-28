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
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private Stage? _stage;
    private IScreen? _screen;

    public ShadowsGame(Profile profile, StopRequest stop, Func<Shell, IScreen> first)
    {
        (_profile, _stop, _first) = (profile, stop, first);
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720, HardwareModeSwitch = false };
        _input = new Hands.Input(Window);
        // One update is one tick of the world, on this computer and on the host alike, even with the window behind another.
        (IsFixedTimeStep, TargetElapsedTime, InactiveSleepTime) = (true, TimeSpan.FromSeconds(Journey.Tick), TimeSpan.Zero);
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Shadows";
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
        _input.Look(IsActive);
        if (_input.Tapped(Keys.F11)) ToggleFullScreen();
        if (_screen is { } screen && screen.Step() is var next && next != screen)
        {
            screen.Dispose();
            _screen = next;
            if (next is null) Exit();
        }
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        var dt = Math.Min(0.25, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        if (_stage is not null && _screen is not null)
        {
            _stage.Set();
            _screen.Draw(dt);
            _stage.Show();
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
        var full = !_graphics.IsFullScreen;
        var screen = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = full ? (screen.Width, screen.Height) : (1280, 720);
        _graphics.IsFullScreen = full;
        _graphics.ApplyChanges();
    }
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;
using Shadows.Game.Look;

namespace Shadows.Game;

/// <summary>Joins the rules to a window, a keyboard and a save file.</summary>
internal sealed class ShadowsGame : Microsoft.Xna.Framework.Game
{
    private const double Autosave = 30, MessageTime = 4.5;

    private readonly GraphicsDeviceManager _graphics;
    private readonly SaveFile _file;
    private readonly SavedGame.Loaded _world;
    private readonly Controls _controls;
    private readonly View _view = new();
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private SpriteBatch _batch = null!;
    private Sheet _sheet = null!;
    private Scene _scene = null!;
    private Hud _hud = null!;
    private RenderTarget2D? _frame;
    private IStrangers? _strangers;
    private Intent _want;
    private string? _message;
    private double _messageLeft, _untilSave = Autosave, _time;
    private bool _help, _showSpeed;
    private double _frameTime = 1 / 60.0, _workTime;

    public ShadowsGame(SaveFile file)
    {
        _file = file;
        (_world, var trouble) = file.Open();
        _help = _world.Claims.HomeOf(_world.Journey.Name) is null;
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720, HardwareModeSwitch = false };
        _controls = new Controls(Window);
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Shadows";
        if (trouble is not null) Say(trouble);
    }

    private Journey Journey => _world.Journey;

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _sheet = new Sheet(GraphicsDevice);
        _scene = new Scene(GraphicsDevice, _batch, _sheet);
        _hud = new Hud(_batch, _sheet);
    }

    protected override void Update(GameTime gameTime)
    {
        var dt = gameTime.ElapsedGameTime.TotalSeconds;
        _time += dt;
        _want = _controls.Read(_view, IsActive, dt);
        if (_controls.Leave) Exit();
        if (_controls.FullScreen) ToggleFullScreen();
        if (_controls.ToggleHelp) _help = !_help;
        if (_controls.ToggleStrangers) ToggleStrangers();
        if (_controls.ToggleSpeed) _showSpeed = !_showSpeed;
        if (_controls.Claim) Claim();
        if (_controls.GiveUp && _world.Claims.Release(Journey.Name)) Say("You have given your dimension up. Anyone may claim it now.");

        for (var left = dt; left > 1e-9; left -= Journey.LongestStep) Journey.Step(_want, Math.Min(left, Journey.LongestStep));
        _strangers?.Step(Math.Min(dt, Journey.LongestStep));
        if ((_want.Dig is { } spot && !Allowed(spot)) || (_want.Place is { } place && !Allowed(place))) Say($"This dimension is held by {_world.Claims.HolderOf(Journey.Here)}. You can walk it, but not change it.");

        if ((_messageLeft -= dt) <= 0) _message = null;
        if ((_untilSave -= dt) <= 0) Save();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = _clock.Elapsed.TotalSeconds;
        _clock.Restart();
        _frameTime += (dt - _frameTime) * 0.05;
        _view.Fit(new Point(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight));
        _view.Follow(Journey.Body, dt);
        if (_frame is null || _frame.Bounds.Size != _view.Size)
        {
            _frame?.Dispose();
            _frame = new RenderTarget2D(GraphicsDevice, _view.Size.X, _view.Size.Y);
        }

        var seen = Journey.InSight(_strangers?.Everyone ?? []).ToArray();
        _scene.Draw(_frame, Journey, _view, seen, _controls.Aim is { } aim && Near(aim) ? aim : null, _time);
        _hud.Draw(Journey, _view, new HudState(_controls.Dial, _want.Turning, Controls.Belt, _controls.Held,
            _world.Claims.HolderOf(Journey.Here), _world.Claims.HomeOf(Journey.Name), _message, _help,
            _showSpeed ? $"{1 / _frameTime:0} frames a second, {_workTime * 1000:0.0} ms each to prepare. Column {Journey.Body.Column}, row {Journey.Body.Feet:0}." : null), _scene.PaletteOf, dt);

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        _batch.Draw(_frame, new Rectangle(_view.Inset.X, _view.Inset.Y, _view.Size.X * _view.Scale, _view.Size.Y * _view.Scale), Color.White);
        _batch.End();
        _workTime += (System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds - _workTime) * 0.05;
        base.Draw(gameTime);
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        Save();
        base.OnExiting(sender, args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frame?.Dispose();
            _hud?.Dispose();
            _scene?.Dispose();
            _sheet?.Dispose();
            _batch?.Dispose();
            _graphics.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Claim() => Say(Journey.Claim() switch
    {
        ClaimOutcome.Granted => $"This dimension is yours. Its combination is {Journey.Here}.",
        ClaimOutcome.AlreadyYours => "This is already yours.",
        ClaimOutcome.HeldByAnother => $"This dimension is held by {_world.Claims.HolderOf(Journey.Here)}.",
        ClaimOutcome.HomeElsewhere => $"You hold {_world.Claims.HomeOf(Journey.Name)}. Hold C to give it up first.",
        _ => "You are between dimensions. Walk on until you have arrived.",
    });

    private void ToggleStrangers()
    {
        _strangers = _strangers is null ? new PracticeStrangers(Journey.Here, Journey.Body.Column) : null;
        Say(_strangers is null ? "The practice strangers are gone." : "Four practice strangers are near, one to four clicks away.");
    }

    private void ToggleFullScreen()
    {
        var full = !_graphics.IsFullScreen;
        var screen = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = full ? (screen.Width, screen.Height) : (1280, 720);
        _graphics.IsFullScreen = full;
        _graphics.ApplyChanges();
    }

    private void Save()
    {
        _untilSave = Autosave;
        try { _file.Save(_world); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say($"Couldn't save: {e.Message}"); }
    }

    private bool Allowed(Spot spot) => _world.Claims.MayChange(Journey.Name, Journey.Curtain.At(spot.X));

    private bool Near(Spot s) => Math.Pow(s.X + 0.5 - Journey.Body.X, 2) + Math.Pow(s.Row + 0.5 - Journey.Body.Feet + Body.Height / 2, 2) <= Journey.ArmsLength * Journey.ArmsLength;

    private void Say(string words) => (_message, _messageLeft) = (words, MessageTime + words.Length * 0.03);
}

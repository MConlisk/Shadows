using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>Everything a screen draws with, and the picture of the land, which is blown up to fill the window.</summary>
internal sealed class Stage : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Sheet _sheet;
    private readonly Art _art;
    private readonly People _people;
    private readonly Herds _herds;
    private readonly Cards _cards;
    private readonly Warp _warp;
    private readonly IPanel[] _panels;
    private RenderTarget2D? _frame, _large;

    public Stage(GraphicsDevice device)
    {
        _device = device;
        _batch = new SpriteBatch(device);
        _warp = new Warp(device, _batch);
        _sheet = new Sheet(device);
        _art = new Art(device);
        Glass = new Glass(_batch);
        Pen = new Pen(_batch, _sheet, new Pieces(device, "glass"));
        _people = new People(device, _batch, _sheet, new Wardrobe());
        _herds = new Herds(device, _batch);
        Scene = new Scene(device, _batch, _sheet, _art, _people, _herds);
        Pictures = new Pictures(device, _batch, () => new Scene(device, _batch, _sheet, _art, _people, _herds));
        _cards = new Cards(device, _batch, Glass, Pen, Pictures);
        Hud = new Hud(_batch, _sheet, Pen, _cards, _people);
        Workshop = new Workshop(_batch, _sheet, Pen);
        ChestPanel = new ChestPanel(_batch, _sheet, Pen);
        PackPanel = new PackPanel(_batch, _sheet, Pen);
        CharacterPanel = new CharacterPanel(_batch, _sheet, _art, Pen, _people);
        Creator = new Creator(_batch, _sheet, _art, Pen, _people);
        TeamPanel = new TeamPanel(Pen);
        DeckPanel = new DeckPanel(Pen, _sheet, _cards);
        VendorPanel = new VendorPanel(_batch, _sheet, Pen, _cards, _people);
        MendPanel = new MendPanel(_batch, _sheet, Pen);
        Menu = new MenuPanel(Pen);
        Finale = new Finale(_batch, _sheet, Pen);
        _panels = [Workshop, PackPanel, CharacterPanel, Creator, TeamPanel, DeckPanel, VendorPanel, MendPanel, Menu];
    }

    public View View { get; } = new();
    /// <summary>What is drawn on once the land has been shown.</summary>
    public Glass Glass { get; }
    public Pen Pen { get; }
    public Scene Scene { get; }
    public Hud Hud { get; }
    public Workshop Workshop { get; }
    public ChestPanel ChestPanel { get; }
    public PackPanel PackPanel { get; }
    public CharacterPanel CharacterPanel { get; }
    public Creator Creator { get; }
    public TeamPanel TeamPanel { get; }
    public DeckPanel DeckPanel { get; }
    public VendorPanel VendorPanel { get; }
    public MendPanel MendPanel { get; }
    public MenuPanel Menu { get; }
    public Finale Finale { get; }
    /// <summary>What is on everybody's cards.</summary>
    public Pictures Pictures { get; }
    /// <summary>Everything a key opens over the land.</summary>
    public IReadOnlyList<IPanel> Panels => _panels;
    public RenderTarget2D Frame => _frame ?? throw new InvalidOperationException("The stage isn't set yet.");

    public void Set()
    {
        _people.Tidy();
        var window = new Point(_device.PresentationParameters.BackBufferWidth, _device.PresentationParameters.BackBufferHeight);
        View.Fit(window);
        Glass.Fit(window);
        if (_frame is null || _frame.Bounds.Size != View.Pixels)
        {
            _frame?.Dispose();
            _frame = new RenderTarget2D(_device, View.Pixels.X, View.Pixels.Y);
        }
        // One and a half pixels can't be drawn, so where it takes that many it is first drawn with two, and then made smaller.
        var (whole, large) = ((int)Math.Ceiling(View.Zoom), new Point(View.Pixels.X * (int)Math.Ceiling(View.Zoom), View.Pixels.Y * (int)Math.Ceiling(View.Zoom)));
        if (whole == View.Zoom || _large?.Bounds.Size == large) return;
        _large?.Dispose();
        _large = new RenderTarget2D(_device, large.X, large.Y);
    }

    /// <summary>Puts the picture of the land in the window. Whatever is drawn from then on goes on the glass in front of it.</summary>
    /// <param name="warpSince">How long ago the ripple through shadow began, if one is to be drawn over the picture.</param>
    public void Show(double warpSince = double.PositiveInfinity)
    {
        var isWhole = View.Zoom == (int)View.Zoom;
        if (!isWhole)
        {
            _device.SetRenderTarget(_large);
            Blow(Frame, _large!.Bounds, SamplerState.PointClamp);
        }
        Clear(Color.Black);
        var picture = isWhole ? (Texture2D)Frame : _large!;
        var how = isWhole ? SamplerState.PointClamp : SamplerState.LinearClamp;
        var isWarping = Warp.IsOn(warpSince);
        if (isWarping && _warp.HasShader) _warp.Draw(_batch, picture, View.Frame, how, View, warpSince);
        else
        {
            Blow(picture, View.Frame, how);
            if (isWarping) PlainWarp(Warp.PlainShare(warpSince));
        }

        void Blow(Texture2D what, Rectangle to, SamplerState how)
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, how);
            _batch.Draw(what, to, Color.White);
            _batch.End();
        }

        // A computer that can't run the shader gets a glow that fades, so that a new dimension is still marked.
        void PlainWarp(float share)
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            _batch.Draw(_sheet.Texture, new Rectangle(0, 0, _device.Viewport.Width, _device.Viewport.Height), Sheet.White, new Color(255, 226, 160) * (0.35f * share * share));
            _batch.End();
        }
    }

    /// <summary>A window with nothing in it, for when there is no land to be shown.</summary>
    public void Clear(Color ink)
    {
        _device.SetRenderTarget(null);
        _device.Clear(ink);
    }

    public void Dispose()
    {
        _frame?.Dispose();
        _large?.Dispose();
        _warp.Dispose();
        Scene.Dispose();
        Pen.Dispose();
        _people.Dispose();
        _herds.Dispose();
        Pictures.Dispose();
        _cards.Dispose();
        _art.Dispose();
        _sheet.Dispose();
        _batch.Dispose();
    }
}

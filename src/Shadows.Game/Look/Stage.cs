using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>Everything a screen draws with, and the picture it draws on before that is blown up to fill the window.</summary>
internal sealed class Stage : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Sheet _sheet;
    private readonly People _people;
    private readonly Cards _cards;
    private RenderTarget2D? _frame;

    public Stage(GraphicsDevice device)
    {
        _device = device;
        _batch = new SpriteBatch(device);
        _sheet = new Sheet(device);
        Pen = new Pen(_batch, _sheet);
        _people = new People(device, _batch, _sheet);
        Scene = new Scene(device, _batch, _sheet, Pen, _people);
        Pictures = new Pictures(device, _batch, () => new Scene(device, _batch, _sheet, Pen, _people));
        _cards = new Cards(device, _batch, Pen, Pictures);
        Hud = new Hud(_batch, _sheet, Pen, _cards);
        Workshop = new Workshop(_batch, _sheet, Pen);
        ChestPanel = new ChestPanel(_batch, _sheet, Pen);
        PackPanel = new PackPanel(_batch, _sheet, Pen);
        CharacterPanel = new CharacterPanel(_batch, _sheet, Pen, _people);
        Creator = new Creator(_batch, _sheet, Pen, _people);
        TeamPanel = new TeamPanel(Pen);
        DeckPanel = new DeckPanel(Pen, _sheet, _cards);
        VendorPanel = new VendorPanel(_batch, _sheet, Pen, _cards);
        MendPanel = new MendPanel(_batch, _sheet, Pen);
        Menu = new MenuPanel(Pen);
        Finale = new Finale(_batch, _sheet, Pen);
    }

    public View View { get; } = new();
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
    public IReadOnlyList<IPanel> Panels => [Workshop, PackPanel, CharacterPanel, Creator, TeamPanel, DeckPanel, VendorPanel, MendPanel, Menu];
    public RenderTarget2D Frame => _frame ?? throw new InvalidOperationException("The stage isn't set yet.");

    public void Set()
    {
        _people.Tidy();
        View.Fit(new Point(_device.PresentationParameters.BackBufferWidth, _device.PresentationParameters.BackBufferHeight));
        if (_frame is not null && _frame.Bounds.Size == View.Size) return;
        _frame?.Dispose();
        // A card can be made of it half way through, and then it is drawn on some more.
        _frame = new RenderTarget2D(_device, View.Size.X, View.Size.Y, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
    }

    public void Show()
    {
        _device.SetRenderTarget(null);
        _device.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        _batch.Draw(Frame, new Rectangle(View.Inset.X, View.Inset.Y, View.Size.X * View.Scale, View.Size.Y * View.Scale), Color.White);
        _batch.End();
    }

    public void Dispose()
    {
        _frame?.Dispose();
        Scene.Dispose();
        Pen.Dispose();
        _people.Dispose();
        Pictures.Dispose();
        _cards.Dispose();
        _sheet.Dispose();
        _batch.Dispose();
    }
}

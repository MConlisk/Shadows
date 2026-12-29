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
    private readonly Pictures _pictures;
    private RenderTarget2D? _frame;

    public Stage(GraphicsDevice device)
    {
        _device = device;
        _batch = new SpriteBatch(device);
        _sheet = new Sheet(device);
        Pen = new Pen(_batch, _sheet);
        _people = new People(device, _batch, _sheet);
        Scene = new Scene(device, _batch, _sheet, Pen, _people);
        _pictures = new Pictures(device);
        Hud = new Hud(_batch, _sheet, Pen, _pictures);
        Workshop = new Workshop(_batch, _sheet, Pen);
        ChestPanel = new ChestPanel(_batch, _sheet, Pen);
        PackPanel = new PackPanel(_batch, _sheet, Pen);
        CharacterPanel = new CharacterPanel(_batch, _sheet, Pen, _people);
        Creator = new Creator(_batch, _sheet, Pen, _people);
        TeamPanel = new TeamPanel(Pen);
        AlbumPanel = new AlbumPanel(_batch, Pen, _pictures, Scene.PaletteOf);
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
    public AlbumPanel AlbumPanel { get; }
    /// <summary>Everything a key opens over the land.</summary>
    public IReadOnlyList<IPanel> Panels => [Workshop, PackPanel, CharacterPanel, Creator, TeamPanel, AlbumPanel];
    public RenderTarget2D Frame => _frame ?? throw new InvalidOperationException("The stage isn't set yet.");

    public void Set()
    {
        _people.Tidy();
        _pictures.Next();
        View.Fit(new Point(_device.PresentationParameters.BackBufferWidth, _device.PresentationParameters.BackBufferHeight));
        if (_frame is not null && _frame.Bounds.Size == View.Size) return;
        _frame?.Dispose();
        _frame = new RenderTarget2D(_device, View.Size.X, View.Size.Y);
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
        _pictures.Dispose();
        _sheet.Dispose();
        _batch.Dispose();
    }
}

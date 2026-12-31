using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// What is on each card. That is what was on the screen when it was made, kept in a file on this computer. The one of the
/// town was never made by anybody, and a file can be lost, so for any that has none the place is drawn as it is now.
/// </summary>
internal sealed class Pictures(GraphicsDevice device, SpriteBatch batch, Func<Scene> newScene) : IDisposable
{
    public const int Wide = 160, Tall = 100;
    /// <summary>How many pixels of the picture there are to a unit of the card.</summary>
    private const int Fine = 2;
    /// <summary>How much of the land goes on a card, in units, and how much of that is over their feet.</summary>
    private const int FromWide = Wide * 3 / 2, FromTall = Tall * 3 / 2, Over = 98;
    /// <summary>Frames to wait after one is drawn, or opening a deck would be a jolt.</summary>
    private const int Pause = 2;

    private readonly Dictionary<Card, Texture2D> _made = [];
    private readonly HashSet<Card> _asked = [];
    private readonly View _view = new();
    private Scene? _scene;
    private RenderTarget2D? _wholeOf;
    private Texture2D? _fresh;
    private string? _folder;
    private int _wait;

    /// <summary>Starts on another world. With no folder, nothing in it is kept.</summary>
    public void Open(string? folder)
    {
        Clear();
        _folder = folder;
    }

    /// <summary>The picture on a card, or null while it isn't ready.</summary>
    public Texture2D? Of(Card card)
    {
        if (_made.TryGetValue(card, out var made)) return made;
        _asked.Add(card);
        return null;
    }

    /// <summary>The part of the screen that would go on a card made now.</summary>
    public static Rectangle Frame(View view, Body body)
    {
        var (x, y) = ((int)Math.Floor(body.X * Sheet.Unit) - view.Corner.X, (int)Math.Round(body.Feet * Sheet.Unit) - view.Corner.Y);
        return new Rectangle(Math.Clamp(x - FromWide / 2, 0, view.Size.X - FromWide), Math.Clamp(y - Over, 0, view.Size.Y - FromTall), FromWide, FromTall);
    }

    /// <summary>Takes a picture off the screen, for the next card there is.</summary>
    public Texture2D Take(Texture2D screen, Rectangle part)
    {
        _fresh?.Dispose();
        return _fresh = Shrink(screen, part);
    }

    /// <summary>A card has come of the picture last taken. It is on that one from now on.</summary>
    public void Give(Card card)
    {
        if (_fresh is not { } picture) return;
        _fresh = null;
        if (_made.Remove(card, out var old)) old.Dispose();
        _made[card] = picture;
        if (PathOf(card) is not { } path) return;
        try
        {
            Directory.CreateDirectory(_folder!);
            using var to = File.Create(path);
            picture.SaveAsPng(to, picture.Width, picture.Height);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // It will be drawn again from the land.
    }

    /// <summary>A card has been thrown away, and what was on it with it.</summary>
    public void Forget(Card card)
    {
        // It is about to be drawn no more, but it may be on the screen this very moment.
        _asked.Remove(card);
        if (_made.Remove(card, out var picture)) picture.Dispose();
        if (PathOf(card) is not { } path) return;
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Gets one picture ready that somebody asked for. Leaves nothing set to draw on. To be called once a frame, before anything is drawn.</summary>
    public void Develop(Lands lands, ClaimBook claims, double time)
    {
        if (_wait-- > 0 || _asked.Count == 0) return;
        var card = _asked.First();
        _asked.Remove(card);
        (_made[card], _wait) = (Load(card) ?? Paint(card, lands, claims, time), Pause);
    }

    public void Dispose()
    {
        Clear();
        _scene?.Dispose();
        _wholeOf?.Dispose();
    }

    private void Clear()
    {
        foreach (var picture in _made.Values) picture.Dispose();
        _made.Clear();
        _asked.Clear();
        _fresh?.Dispose();
        _fresh = null;
    }

    private string? PathOf(Card card) => _folder is null ? null : Path.Combine(_folder, $"{card.Dimension.Code:x12}-{card.X}-{card.Row}.png");

    private Texture2D? Load(Card card)
    {
        if (PathOf(card) is not { } path || !File.Exists(path)) return null;
        try
        {
            using var from = File.OpenRead(path);
            var picture = Texture2D.FromStream(device, from);
            if (picture.Width == Fine * Wide && picture.Height == Fine * Tall) return picture;
            picture.Dispose();
        }
        // Whatever it is that is wrong with it, it can be drawn again.
        catch (Exception e) when (e is not OutOfMemoryException) { }
        return null;
    }

    /// <summary>Goes there, as nobody at all, and looks.</summary>
    private Texture2D Paint(Card card, Lands lands, ClaimBook claims, double time)
    {
        _scene ??= newScene();
        _view.Fit(View.Small);
        _wholeOf ??= new RenderTarget2D(device, _view.Pixels.X, _view.Pixels.Y);
        var nobody = new Journey("nobody", lands, claims, card.Dimension, card.X);
        _view.Place(nobody.Body.X, card.Row);
        _scene.Draw(_wholeOf, _view, new Sights(nobody, claims, lands, [], null, null, [], null, false, time, IsPicture: true, IsEmpty: true));
        return Shrink(_wholeOf, new Rectangle(_view.Size.X / 2 - FromWide / 2, Math.Clamp(card.Row * Sheet.Unit - _view.Corner.Y - Over, 0, _view.Size.Y - FromTall), FromWide, FromTall));
    }

    /// <summary>Copied into a plain picture, since whatever can be drawn on is lost if the window is.</summary>
    private Texture2D Shrink(Texture2D from, Rectangle part)
    {
        using var small = new RenderTarget2D(device, Fine * Wide, Fine * Tall);
        device.SetRenderTarget(small);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp);
        batch.Draw(from, small.Bounds, new Rectangle(part.X * View.Fine, part.Y * View.Fine, part.Width * View.Fine, part.Height * View.Fine), Color.White);
        batch.End();
        device.SetRenderTarget(null);
        var ink = new Color[small.Width * small.Height];
        small.GetData(ink);
        for (var n = 0; n < ink.Length; n++) ink[n].A = 255;
        var picture = new Texture2D(device, small.Width, small.Height);
        picture.SetData(ink);
        return picture;
    }
}

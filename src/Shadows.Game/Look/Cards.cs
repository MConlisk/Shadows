using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>Draws cards: a picture with a pale edge all round it, and room for a few words under it.</summary>
internal sealed class Cards : IDisposable
{
    private const int Edge = 6, Foot = 30;
    /// <summary>A whole card at its own size.</summary>
    public const int Wide = Pictures.Wide + 2 * Edge, Tall = Edge + Pictures.Tall + Foot;
    /// <summary>How big one is that is held at the side of the screen.</summary>
    public const float InHand = 0.5f;

    private static readonly Color Paper = new(238, 230, 208), Rim = new(120, 104, 84), Dark = new(20, 18, 30), Written = new(52, 40, 44), Noted = new(120, 100, 92);

    private readonly SpriteBatch _batch;
    private readonly Glass _glass;
    private readonly Pen _pen;
    private readonly Pictures _pictures;
    private readonly Texture2D _plain;

    public Cards(GraphicsDevice device, SpriteBatch batch, Glass glass, Pen pen, Pictures pictures)
    {
        (_batch, _glass, _pen, _pictures, _plain) = (batch, glass, pen, pictures, new Texture2D(device, 1, 1));
        _plain.SetData([Color.White]);
    }

    /// <summary>Where the one in hand is held, in the corner of the screen.</summary>
    public static Vector2 HandOf(Glass glass) => new(glass.Size.X - 58, glass.Size.Y - 42);

    /// <summary>
    /// Draws some in the middle of whatever else is being drawn. They are turned and shrunk, which takes a smoother way of
    /// drawing than everything about them.
    /// </summary>
    public void Smoothly(Action draw)
    {
        _batch.End();
        _glass.Begin(isSmooth: true);
        draw();
        _batch.End();
        _glass.Begin();
    }

    public void Draw(Card card, Vector2 middle, float scale, float tilt, Color ink) => Draw(_pictures.Of(card), middle, scale, tilt, ink);

    public void Draw(Texture2D? picture, Vector2 middle, float scale, float tilt, Color ink)
    {
        Sheet(new Vector2(2, 3), Wide + 4, Tall + 4, Color.Black * (0.4f * ink.A / 255f));
        Sheet(Vector2.Zero, Wide + 2, Tall + 2, Mix(Rim, ink));
        Sheet(Vector2.Zero, Wide, Tall, Mix(Paper, ink));
        var up = new Vector2(0, (Edge - Foot) / 2f);
        Sheet(up, Pictures.Wide, Pictures.Tall, Mix(Dark, ink));
        // There is more in the picture than there are units across it.
        if (picture is { IsDisposed: false }) _batch.Draw(picture, At(up), null, ink, tilt, new Vector2(picture.Width, picture.Height) / 2, scale * Pictures.Wide / picture.Width, SpriteEffects.None, 0);

        Vector2 At(Vector2 off) => middle + Vector2.Transform(off * scale, Matrix.CreateRotationZ(tilt));
        void Sheet(Vector2 off, float wide, float tall, Color with) => _batch.Draw(_plain, At(off), null, with, tilt, new Vector2(0.5f), new Vector2(wide, tall) * scale, SpriteEffects.None, 0);
    }

    /// <summary>Light round the edge of one, drawn before it is.</summary>
    public void DrawHalo(Vector2 middle, float scale, float tilt, Color ink)
    {
        for (var n = 4; n >= 1; n--) _batch.Draw(_plain, middle, null, ink * (0.3f - n * 0.05f), tilt, new Vector2(0.5f), new Vector2(Wide + n * 7, Tall + n * 7) * scale, SpriteEffects.None, 0);
    }

    /// <summary>What is written under the picture, on one that is held straight and at its own size.</summary>
    public void Write(string name, string note, Vector2 middle, bool isBad = false)
    {
        var (x, y) = ((int)middle.X, (int)middle.Y + Tall / 2 - Foot);
        _pen.Print(name, x, y + 1, isBad ? new Color(176, 32, 24) : Written);
        _pen.Print(note, x, y + 17, Noted, Pen.Small);
    }

    public void Dispose() => _plain.Dispose();

    private static Color Mix(Color of, Color ink) => new(of.R * ink.R / 255, of.G * ink.G / 255, of.B * ink.B / 255, (int)ink.A);
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>What somebody is doing. Each has a row of pictures of its own.</summary>
internal enum Act : byte
{
    Stand,
    Walk,
    Run,
    Leap,
    /// <summary>Falling a long way, or going up a ladder.</summary>
    Fall,
    Strike,
    Die,
}

/// <summary>Draws people. Each way of looking and dressing is put together once, the first time anyone does, and kept.</summary>
internal sealed class People(GraphicsDevice device, SpriteBatch batch, Sheet sheet, Wardrobe wardrobe) : IDisposable
{
    /// <summary>Pictures kept. Trying on every hat there is makes a lot of them.</summary>
    private const int Most = 72;
    /// <summary>From the middle of somebody's feet to the top left of one of their pictures.</summary>
    private static readonly Vector2 Foot = new(Wardrobe.Wide / 2, Wardrobe.Tall);
    private static readonly int[] Many = [5, 8, 8, 4, 4, 6, 10];
    private static readonly int[] EyeOffsets = [-3, 0];

    /// <summary>Horns, and thorns down the back and on the shoulders, from the top of the head.</summary>
    private static readonly Taint.Thorn[] Thorns =
    [
        new(-3, 3, -0.5f, -1, 9), new(3, 3, 0.45f, -1, 9), new(5, 16, 1, -0.9f, 9), new(5, 21, 1, -0.45f, 9), new(4, 27, 1, -0.2f, 6), new(-5, 16, -0.9f, -0.8f, 7),
    ];

    private readonly Dictionary<(Guise Guise, Color? Metal), Texture2D> _dressed = [];
    private readonly Dictionary<Guise, (Texture2D Black, Texture2D Shine)> _tainted = [];
    /// <summary>Only the first picture of somebody. Those take no time to make.</summary>
    private readonly Dictionary<Guise, Texture2D> _still = [];

    public Wardrobe Wardrobe => wardrobe;

    /// <summary>How many pictures there are of somebody doing something.</summary>
    public static int CountOf(Act act) => Many[(int)act];

    /// <summary>Makes room for more. Only between one frame and the next: nothing about to be drawn can be thrown away.</summary>
    public void Tidy()
    {
        if (_dressed.Count + 2 * _tainted.Count + _still.Count / 16 > Most) Dispose();
    }

    /// <param name="foot">The middle of their feet.</param>
    /// <param name="within">Nothing of them is drawn outside this, if there is one. A sword goes a long way round.</param>
    public void Draw(in Guise guise, Act act, int frame, Vector2 foot, int facing, Color ink, float scale = Art.Scale, Color? metal = null, Rectangle? within = null) =>
        Draw(Picture(guise, metal), act, frame, foot, facing, ink, scale, within);

    /// <summary>Somebody that the corruption has got into, or only what shines of them.</summary>
    public void DrawTainted(in Guise guise, Act act, int frame, Vector2 foot, int facing, Color ink, bool shines = false)
    {
        var (black, shine) = Tainted(guise);
        Draw(shines ? shine : black, act, frame, foot, facing, ink, Art.Scale);
    }

    /// <summary>A part of somebody standing still, to choose from.</summary>
    /// <param name="part">Of their first picture, in which they face west.</param>
    public void DrawPart(in Guise guise, Rectangle part, Vector2 where, Color ink, float scale = 1)
    {
        if (!_still.TryGetValue(guise, out var picture)) _still[guise] = picture = Made(wardrobe.Dress(guise, isOne: true), Wardrobe.Wide, Wardrobe.Tall);
        batch.Draw(picture, where, part, ink, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }

    /// <summary>A card held up in front of them, and the arm that holds it.</summary>
    /// <param name="foot">The middle of their feet.</param>
    public void DrawCard(Looks looks, Vector2 foot, int facing, float alpha)
    {
        Box(1, 14.5f, 4, 2, Wardrobe.SleeveOf(looks));
        Box(4.5f, 16, 1.5f, 2, wardrobe.SkinOf(looks));
        Box(4, 23.5f, 6, 8, new Color(30, 24, 32));
        Box(4.5f, 23, 5, 7, new Color(238, 230, 208));
        Box(5, 22.5f, 4, 3, new Color(110, 168, 214));
        Box(5, 20, 4, 1.5f, new Color(92, 158, 84));

        void Box(float from, float up, float wide, float tall, Color ink) =>
            batch.Draw(sheet.Texture, new Vector2(facing < 0 ? foot.X - from - wide : foot.X + from, foot.Y - up), Sheet.White, ink * alpha, 0, Vector2.Zero, new Vector2(wide, tall) / 2, SpriteEffects.None, 0);
    }

    /// <summary>Two sparks where the eyes of somebody are.</summary>
    public void DrawEyes(Looks looks, Act act, int frame, Vector2 foot, int facing, Color ink)
    {
        var many = Many[(int)act];
        var head = wardrobe.HeadOf(looks, (int)act, (frame % many + many) % many);
        foreach (var from in EyeOffsets)
        {
            var across = (head.X + from - Foot.X) * Art.Scale;
            batch.Draw(sheet.Texture, foot + new Vector2(facing < 0 ? across : -across - 0.5f, (head.Y + 5 - Foot.Y) * Art.Scale), Sheet.White, ink, 0, Vector2.Zero, new Vector2(0.5f, 1) / 2, SpriteEffects.None, 0);
        }
    }

    public void Dispose()
    {
        foreach (var picture in _dressed.Values.Concat(_still.Values).Concat(_tainted.Values.SelectMany(t => new[] { t.Black, t.Shine }))) picture.Dispose();
        _dressed.Clear();
        _tainted.Clear();
        _still.Clear();
    }

    /// <summary>They were all drawn facing west.</summary>
    private void Draw(Texture2D picture, Act act, int frame, Vector2 foot, int facing, Color ink, float scale, Rectangle? within = null)
    {
        var many = Many[(int)act];
        var (x, y) = ((frame % many + many) % many * Wardrobe.Wide, (int)act * Wardrobe.Tall);
        var part = new Rectangle(0, 0, Wardrobe.Wide, Wardrobe.Tall);
        if (within is { } edges)
        {
            var corner = foot - Foot * scale;
            var (left, top) = ((int)MathF.Ceiling((edges.Left - corner.X) / scale), (int)MathF.Ceiling((edges.Top - corner.Y) / scale));
            part = Rectangle.Intersect(part, new Rectangle(left, top, (int)((edges.Right - corner.X) / scale) - left, (int)((edges.Bottom - corner.Y) / scale) - top));
            if (part.IsEmpty) return;
        }
        var from = new Rectangle(x + (facing < 0 ? part.X : Wardrobe.Wide - part.Right), y + part.Y, part.Width, part.Height);
        batch.Draw(picture, foot, from, ink, 0, Foot - part.Location.ToVector2(), scale, facing < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
    }

    private Texture2D Picture(in Guise guise, Color? metal)
    {
        var key = (guise with { Worn = guise.Worn with { IsHoldingCard = false } }, metal);
        if (_dressed.TryGetValue(key, out var picture)) return picture;
        return _dressed[key] = Made(wardrobe.Dress(guise, metal));
    }

    private (Texture2D Black, Texture2D Shine) Tainted(in Guise guise)
    {
        if (_tainted.TryGetValue(guise, out var pictures)) return pictures;
        const int wide = Wardrobe.Wide, tall = Wardrobe.Tall;
        var plain = wardrobe.Dress(guise);
        var (all, bright, looks) = (new Color[plain.Length], new Color[plain.Length], guise.Looks);
        for (var row = 0; row < Wardrobe.Down; row++)
            for (var column = 0; column < Many[row]; column++)
            {
                var (one, corner) = (new Color[wide * tall], row * tall * Wardrobe.SheetWide + column * wide);
                for (var n = 0; n < one.Length; n++) one[n] = plain[corner + n / wide * Wardrobe.SheetWide + n % wide];
                var head = wardrobe.HeadOf(looks, row, column);
                // Nothing grows out of anybody who is going down.
                var isUp = row != (int)Act.Die || column < 2;
                var (black, shine) = Taint.Of(one, wide, (uint)looks.Code.GetHashCode() % 97, 6, isUp ? [.. Thorns.Select(t => t with { X = t.X + head.X, Y = t.Y + head.Y })] : [], isUp ? new Rectangle(head.X - 3, head.Y + 5, 4, 2) : default);
                for (var n = 0; n < one.Length; n++) (all[corner + n / wide * Wardrobe.SheetWide + n % wide], bright[corner + n / wide * Wardrobe.SheetWide + n % wide]) = (black[n], shine[n]);
            }
        return _tainted[guise] = (Made(all), Made(bright));
    }

    private Texture2D Made(Color[] ink, int wide = Wardrobe.SheetWide, int tall = Wardrobe.SheetTall)
    {
        var picture = new Texture2D(device, wide, tall);
        picture.SetData(ink);
        return picture;
    }
}

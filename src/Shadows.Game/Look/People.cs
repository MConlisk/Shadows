using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>Draws people. Each way of looking and dressing is painted once, the first time anyone does, and kept.</summary>
internal sealed class People(GraphicsDevice device, SpriteBatch batch, Sheet sheet) : IDisposable
{
    /// <summary>Pictures kept. Trying on every hat there is makes a lot of them.</summary>
    private const int Most = 400;

    private static readonly Rectangle WholeFigure = new(0, 0, Figure.Wide, Figure.Tall);
    /// <summary>Room round somebody that the corruption has got into, for all that has grown out of them.</summary>
    private const int Side = 5, Over = 6, TaintedWide = Figure.Wide + 2 * Side, TaintedTall = Figure.Tall + Over;
    /// <summary>Horns, and thorns down the back and on the shoulders.</summary>
    private static readonly Taint.Thorn[] Thorns =
    [
        new(7, 4, -0.55f, -1, 5), new(10, 4, 0.35f, -1, 4), new(5, 10, -1, -0.9f, 5), new(5, 13, -1, -0.45f, 5), new(5, 16, -1, -0.2f, 3), new(10, 10, 0.9f, -0.8f, 4),
    ];
    private static readonly Rectangle EyesAt = new(Side + 9, Over + 5, 2, 2);

    private readonly Dictionary<(Looks Looks, Outfit Worn), Texture2D> _painted = [];
    private readonly Dictionary<(Looks Looks, Outfit Worn), (Texture2D Black, Texture2D Shine)> _tainted = [];

    /// <summary>Makes room for more. Only between one frame and the next: nothing about to be drawn can be thrown away.</summary>
    public void Tidy()
    {
        if (_painted.Count + _tainted.Count > Most) Dispose();
    }

    /// <param name="where">The top left of the picture, or of the part of it that is drawn.</param>
    public void Draw(Looks looks, Outfit outfit, int frame, Vector2 where, int facing, Color ink, int scale = 1, Rectangle? part = null) =>
        batch.Draw(Picture(looks, outfit), where, From(frame, part ?? WholeFigure), ink, 0, Vector2.Zero, scale, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

    /// <summary>Somebody that the corruption has got into, or only what shines of them.</summary>
    /// <param name="where">The top left of their picture, had they still been as they were.</param>
    public void DrawTainted(Looks looks, Outfit outfit, int frame, Vector2 where, int facing, Color ink, bool shines = false)
    {
        var (black, shine) = Tainted(looks, outfit);
        batch.Draw(shines ? shine : black, where - new Vector2(Side, Over), new Rectangle(frame * TaintedWide, 0, TaintedWide, TaintedTall), ink, 0, Vector2.Zero, 1, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    /// <summary>Lying on their back, around a point.</summary>
    public void DrawFallen(Looks looks, Outfit outfit, Vector2 middle, int facing, Color ink) =>
        batch.Draw(Picture(looks, outfit), middle, From(0, WholeFigure), ink, -MathF.PI / 2 * facing, new Vector2(Figure.Wide / 2f, Figure.Tall / 2f), 1, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

    /// <summary>A sword or a spear held out some way from a hand, or if it is neither, a fist.</summary>
    /// <param name="metal">What its blade looks like, if that isn't like whatever it is made of.</param>
    public void DrawWeapon(Item held, Color skin, Vector2 hand, float way, float alpha, int scale = 1, Color? metal = null)
    {
        if (held.AsGear is not (Gear.Sword or Gear.Spear, _) || held.AsGear is not var (gear, grade))
        {
            batch.Draw(sheet.Texture, hand, Sheet.White, skin * alpha, way, new Vector2(-1.2f, 1), new Vector2(3.4f, 1.5f) * scale, SpriteEffects.None, 0);
            return;
        }
        var spear = gear == Gear.Spear;
        // A spear is held partway along, and a sword by its end.
        var grip = new Vector2(spear ? 6 : -3, 2.5f);
        batch.Draw(sheet.Texture, hand, Sheet.Blade(spear, false), Color.White * alpha, way, grip, 1.15f * scale, SpriteEffects.None, 0);
        batch.Draw(sheet.Texture, hand, Sheet.Blade(spear, true), (metal ?? Sheet.ColourOf(grade)) * alpha, way, grip, 1.15f * scale, SpriteEffects.None, 0);
    }

    /// <summary>A weapon carried over the shoulder. Drawn before whoever carries it, so that it is behind them.</summary>
    /// <param name="where">The top left of their picture.</param>
    public void DrawShouldered(Item held, Vector2 where, int facing, float alpha, int scale = 1, Color? metal = null)
    {
        if (Weapon.Is(held)) DrawWeapon(held, default, where + new Vector2(Figure.Wide / 2 + facing * 2, 16) * scale, facing < 0 ? -0.5f : MathF.PI + 0.5f, alpha, scale, metal);
    }

    /// <summary>A card held up in front of them, and the arm that holds it.</summary>
    /// <param name="where">The top left of their picture.</param>
    /// <param name="lift">How far they have risen in the middle of a step.</param>
    public void DrawCard(Looks looks, Vector2 where, int facing, int lift, float alpha)
    {
        var (x, y) = ((int)where.X + Figure.Wide / 2, (int)where.Y - lift);
        Box(3, 11, 5, 2, Figure.ColourOf(Feature.ClothesColour, looks[Feature.ClothesColour])!.Value);
        Box(7, 9, 2, 3, Figure.SkinOf(looks));
        Box(5, 1, 8, 9, new Color(238, 230, 208));
        Box(6, 2, 6, 4, new Color(110, 168, 214));
        Box(6, 5, 6, 2, new Color(92, 158, 84));

        void Box(int from, int down, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(facing < 0 ? x - from - wide : x + from, y + down, wide, tall), Sheet.White, ink * alpha);
    }

    /// <summary>A bow held out in front, and an arrow on the string of it but for the moment after it was let go.</summary>
    /// <param name="where">The top of their head, in the middle.</param>
    /// <param name="swing">How long ago that was, 1 being long enough.</param>
    /// <param name="isTainted">The corruption has got into whoever holds it.</param>
    public void DrawBow(Looks looks, Vector2 where, int facing, float swing, float alpha, bool isTainted = false)
    {
        var (x, y, isDrawn) = ((int)where.X, (int)where.Y, swing >= 1);
        Box(4, 13, 5, 2, isTainted ? Taint.Edge : Figure.ColourOf(Feature.ClothesColour, looks[Feature.ClothesColour])!.Value);
        Box(8, 13, 2, 2, isTainted ? Taint.Edge : Figure.SkinOf(looks));
        var wood = isTainted ? new Color(64, 40, 92) : new Color(166, 116, 68);
        Box(7, 6, 1, 2, wood);
        Box(8, 8, 1, 3, wood);
        Box(9, 11, 1, 6, wood);
        Box(8, 17, 1, 3, wood);
        Box(7, 20, 1, 2, wood);
        Box(isDrawn ? 5 : 7, 8, 1, 12, (isTainted ? Taint.Lightning : new Color(226, 222, 210)) * 0.7f);
        if (isDrawn) Box(4, 13, 8, 1, new Color(206, 212, 224));

        void Box(int from, int down, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(facing < 0 ? x - from - wide : x + from, y + down, wide, tall), Sheet.White, ink * alpha);
    }

    public void Dispose()
    {
        foreach (var picture in _painted.Values.Concat(_tainted.Values.SelectMany(t => new[] { t.Black, t.Shine }))) picture.Dispose();
        _painted.Clear();
        _tainted.Clear();
    }

    private static Rectangle From(int frame, Rectangle part) => part with { X = part.X + frame * Figure.Wide };

    private Texture2D Picture(Looks looks, Outfit outfit)
    {
        // What is in their hand is drawn apart from them.
        var key = (looks, outfit with { Held = default, IsHoldingCard = false });
        if (_painted.TryGetValue(key, out var picture)) return picture;
        picture = new Texture2D(device, Figure.Wide * Figure.Frames, Figure.Tall);
        picture.SetData(Figure.Paint(looks, outfit));
        return _painted[key] = picture;
    }

    private (Texture2D Black, Texture2D Shine) Tainted(Looks looks, Outfit outfit)
    {
        var key = (looks, outfit with { Held = default, IsHoldingCard = false });
        if (_tainted.TryGetValue(key, out var pictures)) return pictures;
        var (plain, all, bright) = (Figure.Paint(looks, outfit), new Color[TaintedWide * Figure.Frames * TaintedTall], new Color[TaintedWide * Figure.Frames * TaintedTall]);
        for (var frame = 0; frame < Figure.Frames; frame++)
        {
            var one = new Color[TaintedWide * TaintedTall];
            for (var y = 0; y < Figure.Tall; y++) for (var x = 0; x < Figure.Wide; x++) one[(y + Over) * TaintedWide + x + Side] = plain[y * Figure.Wide * Figure.Frames + frame * Figure.Wide + x];
            var lift = frame is 2 or 4 ? 1 : 0;
            var (black, shine) = Taint.Of(one, TaintedWide, (uint)looks.GetHashCode() % 97, 4, [.. Thorns.Select(t => t with { X = t.X + Side, Y = t.Y + Over - lift })], EyesAt with { Y = EyesAt.Y - lift });
            for (var n = 0; n < one.Length; n++) (all[At(n)], bright[At(n)]) = (black[n], shine[n]);

            int At(int n) => n / TaintedWide * TaintedWide * Figure.Frames + frame * TaintedWide + n % TaintedWide;
        }
        return _tainted[key] = (Made(all), Made(bright));

        Texture2D Made(Color[] ink)
        {
            var picture = new Texture2D(device, TaintedWide * Figure.Frames, TaintedTall);
            picture.SetData(ink);
            return picture;
        }
    }
}

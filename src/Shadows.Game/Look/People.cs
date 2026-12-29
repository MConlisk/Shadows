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
    private readonly Dictionary<(Looks Looks, Outfit Worn), Texture2D> _painted = [];

    /// <summary>Makes room for more. Only between one frame and the next: nothing about to be drawn can be thrown away.</summary>
    public void Tidy()
    {
        if (_painted.Count > Most) Dispose();
    }

    /// <param name="where">The top left of the picture, or of the part of it that is drawn.</param>
    public void Draw(Looks looks, Outfit outfit, int frame, Vector2 where, int facing, Color ink, int scale = 1, Rectangle? part = null) =>
        batch.Draw(Picture(looks, outfit), where, From(frame, part ?? WholeFigure), ink, 0, Vector2.Zero, scale, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

    /// <summary>Lying on their back, around a point.</summary>
    public void DrawFallen(Looks looks, Outfit outfit, Vector2 middle, int facing, Color ink) =>
        batch.Draw(Picture(looks, outfit), middle, From(0, WholeFigure), ink, -MathF.PI / 2 * facing, new Vector2(Figure.Wide / 2f, Figure.Tall / 2f), 1, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

    /// <summary>A sword or a spear held out some way from a hand, or if it is neither, a fist.</summary>
    public void DrawWeapon(Item held, Color skin, Vector2 hand, float way, float alpha, int scale = 1)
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
        batch.Draw(sheet.Texture, hand, Sheet.Blade(spear, true), Sheet.ColourOf(grade) * alpha, way, grip, 1.15f * scale, SpriteEffects.None, 0);
    }

    /// <summary>A weapon carried over the shoulder. Drawn before whoever carries it, so that it is behind them.</summary>
    /// <param name="where">The top left of their picture.</param>
    public void DrawShouldered(Item held, Vector2 where, int facing, float alpha, int scale = 1)
    {
        if (Weapon.Is(held)) DrawWeapon(held, default, where + new Vector2(Figure.Wide / 2 + facing * 2, 16) * scale, facing < 0 ? -0.5f : MathF.PI + 0.5f, alpha, scale);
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
    public void DrawBow(Looks looks, Vector2 where, int facing, float swing, float alpha)
    {
        var (x, y, isDrawn) = ((int)where.X, (int)where.Y, swing >= 1);
        Box(4, 13, 5, 2, Figure.ColourOf(Feature.ClothesColour, looks[Feature.ClothesColour])!.Value);
        Box(8, 13, 2, 2, Figure.SkinOf(looks));
        var wood = new Color(166, 116, 68);
        Box(7, 6, 1, 2, wood);
        Box(8, 8, 1, 3, wood);
        Box(9, 11, 1, 6, wood);
        Box(8, 17, 1, 3, wood);
        Box(7, 20, 1, 2, wood);
        Box(isDrawn ? 5 : 7, 8, 1, 12, new Color(226, 222, 210) * 0.7f);
        if (isDrawn) Box(4, 13, 8, 1, new Color(206, 212, 224));

        void Box(int from, int down, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(facing < 0 ? x - from - wide : x + from, y + down, wide, tall), Sheet.White, ink * alpha);
    }

    public void Dispose()
    {
        foreach (var picture in _painted.Values) picture.Dispose();
        _painted.Clear();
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
}

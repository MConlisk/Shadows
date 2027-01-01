using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>Anything that can be carried, as a picture sixteen pixels across.</summary>
internal static class Icons
{
    public const int Size = 16;

    /// <param name="p">Earth and rock look like the dimension underfoot.</param>
    public static void Draw(SpriteBatch batch, Sheet sheet, Item item, int x, int y, in Palette p, float fade = 1)
    {
        var place = new Rectangle(x, y, Size, Size);
        if (item.AsGear is var (gear, grade))
        {
            batch.Draw(sheet.Texture, place, Sheet.Tool(gear, false), Color.White * fade);
            batch.Draw(sheet.Texture, place, Sheet.Tool(gear, true), Sheet.ColourOf(grade) * fade);
            return;
        }
        if (item.AsSealed is not null)
        {
            DrawSealed(batch, sheet, place, fade);
            return;
        }
        if (item.AsPolicy is not null)
        {
            DrawPolicy(batch, sheet, place, fade);
            return;
        }
        if (item.AsGood is { } good)
        {
            batch.Draw(sheet.Texture, place, Sheet.Good(good), Color.White * fade);
            return;
        }
        if (item.AsPart is { } part)
        {
            if (part.IsGenerator() || part == Part.Grinder)
            {
                DrawEngine(batch, sheet, part, new Vector2(x, y), 0, fade);
                return;
            }
            batch.Draw(sheet.Texture, place, Sheet.Of(part, false), Color.White * fade);
            // The eye of a detector is a hole until something looks out of it.
            if (part.IsDetector()) batch.Draw(sheet.Texture, new Rectangle(x + 6, y + 6, 4, 4), Sheet.White, Sheet.LensOf(part) * fade);
            return;
        }
        if (item.AsTile is not { } tile) return;
        if (tile.Bench() is var (station, level))
        {
            var at = new Vector2(x, y + 2);
            batch.Draw(sheet.Texture, at, Sheet.Bench(station, false), Color.White * fade);
            batch.Draw(sheet.Texture, at, Sheet.Bench(station, true), TrimOf(station, level) * fade);
            return;
        }
        var (from, ink) = tile switch
        {
            Tile.Dirt or Tile.Turf => (Sheet.Earth(1), p.Earth),
            Tile.Sand or Tile.Snow => (Sheet.Sand(1), p.ColourOf(tile)),
            Tile.Ash or Tile.Clay => (Sheet.Earth(1), p.ColourOf(tile)),
            Tile.Stone => (Sheet.Rock(1), p.Rock),
            Tile.Wood => (Sheet.Planks(0), Color.White),
            Tile.ClaimStone => (Sheet.ClaimStone, Color.White),
            Tile.Lamp => (Sheet.Lamp(true), Color.White),
            Tile.Ladder => (Sheet.Ladder, Color.White),
            Tile.Door => (Sheet.Door(false), Color.White),
            Tile.Chest => (Sheet.Chest(tile), Color.White),
            Tile.Brick or Tile.BoundBrick => (Sheet.Brick(tile == Tile.BoundBrick), Color.White),
            Tile.Glass => (Sheet.Glass, Color.White),
            Tile.Platform => (Sheet.Platform, Color.White),
            Tile.Cart => (Sheet.Cart, Color.White),
            _ => (Sheet.Rock(1), p.DeepRock),
        };
        batch.Draw(sheet.Texture, place, from, ink * fade);
        if (tile.IsOre()) batch.Draw(sheet.Texture, place, Sheet.Ore(0), Sheet.OreColour(tile) * fade);
    }

    /// <summary>Whatever makes power, or grinds, with what goes round on it so far round.</summary>
    public static void DrawEngine(SpriteBatch batch, Sheet sheet, Part part, Vector2 at, float turn, float fade = 1)
    {
        // A water wheel is held from in front, and the others from behind.
        if (part == Part.WaterWheel) DrawRotor();
        batch.Draw(sheet.Texture, at, Sheet.Engine(part), Color.White * fade);
        if (part != Part.WaterWheel) DrawRotor();

        void DrawRotor()
        {
            if (Sheet.Rotor(part) is var (from, hub)) batch.Draw(sheet.Texture, at + hub, from, Color.White * fade, turn, new Vector2(from.Width / 2f), 1, SpriteEffects.None, 0);
        }
    }

    /// <summary>Something in its place on the belt, with how many of it there are left. A place that has run out is dim.</summary>
    public static void DrawKept(SpriteBatch batch, Sheet sheet, Pen pen, Journey journey, Item item, Rectangle place, in Palette p)
    {
        // What a wire cutter has left in it is wire.
        var (has, count) = (journey.Has(item), journey.Has(item == Item.Cutter ? Part.Wire : item));
        Draw(batch, sheet, item, place.X + 2, place.Y + 2, p, has == 0 ? 0.28f : journey.Character.CanUse(item) ? 1 : 0.4f);
        if (has > 0 && count > 0 && item != Tile.ClaimStone && (item.AsGear is null || item == Item.Cutter)) Grid.DrawCount(pen, place, count);
    }

    /// <summary>A card with a blob of wax on it.</summary>
    private static void DrawSealed(SpriteBatch batch, Sheet sheet, Rectangle place, float fade)
    {
        Box(2, 1, 12, 14, new Color(238, 230, 208));
        Box(3, 2, 10, 6, new Color(110, 168, 214));
        Box(3, 6, 10, 3, new Color(92, 158, 84));
        batch.Draw(sheet.Texture, new Rectangle(place.X + 8, place.Y + 8, 7, 7), Sheet.Disc, Wax * fade);
        Box(10, 10, 2, 2, new Color(255, 178, 160));

        void Box(int x, int y, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(place.X + x, place.Y + y, wide, tall), Sheet.White, ink * fade);
    }

    /// <summary>A card with a band of teal and a seal on it, for what the insurance agent hands over.</summary>
    private static void DrawPolicy(SpriteBatch batch, Sheet sheet, Rectangle place, float fade)
    {
        Box(2, 1, 12, 14, new Color(238, 230, 208));
        Box(3, 2, 10, 6, new Color(64, 150, 138));
        Box(3, 8, 10, 2, new Color(196, 154, 58));
        batch.Draw(sheet.Texture, new Rectangle(place.X + 8, place.Y + 9, 7, 7), Sheet.Disc, new Color(64, 150, 138) * fade);
        Box(10, 11, 2, 2, new Color(238, 230, 208));

        void Box(int x, int y, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(place.X + x, place.Y + y, wide, tall), Sheet.White, ink * fade);
    }

    public static readonly Color Wax = new(176, 42, 52);

    /// <summary>A card, where what is in hand is shown.</summary>
    public static void DrawCard(Pen pen, Rectangle place)
    {
        pen.Box(place.X + 4, place.Y + 3, 12, 14, new Color(238, 230, 208));
        pen.Box(place.X + 5, place.Y + 4, 10, 6, new Color(110, 168, 214));
        pen.Box(place.X + 5, place.Y + 8, 10, 3, new Color(92, 158, 84));
    }

    /// <summary>The place on the belt for digging, or for fists.</summary>
    public static void DrawHand(SpriteBatch batch, Sheet sheet, Wardrobe wardrobe, Journey journey, bool fist, int x, int y, in Palette p)
    {
        if (!fist && journey.Best(Gear.Pick) is { } grade) Draw(batch, sheet, new Item(Gear.Pick, grade), x, y, p);
        else
        {
            var looks = journey.Character.Looks;
            // A pale edge, or dark hands would be lost in the dark behind them.
            foreach (var (across, down) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                batch.Draw(sheet.Texture, new Vector2(x + across, y + down), Sheet.Hand(fist, false), new Color(250, 246, 236) * 0.35f);
            batch.Draw(sheet.Texture, new Vector2(x, y), Sheet.Hand(fist, false), wardrobe.SkinOf(looks));
            batch.Draw(sheet.Texture, new Vector2(x, y), Sheet.Hand(fist, true), Wardrobe.SleeveOf(looks));
        }
    }

    /// <summary>A bench is trimmed with the best it can work. A builder's bench works nothing, so its trim is what it was bettered with.</summary>
    public static Color TrimOf(Station station, int level) =>
        Sheet.ColourOf(Craft.GradesAt(station, level) is [.., var best] ? best : level switch { 1 => Grade.Wood, 2 => Grade.Stone, _ => Grade.Iron });
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>How one block is to be drawn, apart from what it is and where.</summary>
internal readonly record struct Pose()
{
    /// <summary>How far round it is, clockwise.</summary>
    public float Turn { get; init; }
    /// <summary>Less than 1 one way for something seen partly edge on.</summary>
    public Vector2 Scale { get; init; } = Vector2.One;
    public float Shade { get; init; } = 1;
    /// <summary>For a door, that somebody is in it. For a lamp, that it isn't lit.</summary>
    public bool IsOther { get; init; }
}

/// <summary>Draws anything that can be built with, whether it is part of the land or on its way somewhere.</summary>
internal sealed class Blocks(SpriteBatch batch, Sheet sheet)
{
    private const int U = Sheet.Unit;

    /// <param name="roll">Which of the ways of drawing it, for kinds that have several.</param>
    /// <param name="across">Tells one board from the next.</param>
    public void Draw(Tile tile, uint roll, int across, in Palette p, Vector2 middle, in Pose pose, bool isDeep = false)
    {
        var how = pose;
        switch (tile)
        {
            case Tile.Dirt: Layer(Sheet.Earth(roll), p.Earth); break;
            case Tile.Turf:
                Layer(Sheet.Earth(roll), p.Earth);
                Layer(Sheet.Sod(roll), p.Grass);
                break;
            case Tile.Sand or Tile.Snow: Layer(Sheet.Sand(roll), p.ColourOf(tile)); break;
            case Tile.Ash or Tile.Clay: Layer(Sheet.Earth(roll), p.ColourOf(tile)); break;
            case Tile.Stone: Layer(Sheet.Rock(roll), p.Rock); break;
            case Tile.Wood: Layer(Sheet.Planks(across), Color.White); break;
            case Tile.Lamp: Layer(Sheet.Lamp(!how.IsOther), Color.White); break;
            case Tile.Ladder: Layer(Sheet.Ladder, Color.White); break;
            case Tile.Brick or Tile.BoundBrick: Layer(Sheet.Brick(tile == Tile.BoundBrick), Color.White); break;
            case Tile.OldStone: Layer(Sheet.OldStone(roll), p.OldStone); break;
            case Tile.OldBrick: Layer(Sheet.OldBrick(roll), Color.White); break;
            case Tile.Spikes or Tile.DartThrower or Tile.FireVent or Tile.LooseStone: Layer(Sheet.Trap(tile), Color.White); break;
            case Tile.Glass: Layer(Sheet.Glass, Color.White); break;
            case Tile.Door: Layer(Sheet.Door(how.IsOther), Color.White); break;
            case Tile.Platform: Layer(Sheet.Platform, Color.White); break;
            case Tile.Cart: Layer(Sheet.Cart, Color.White); break;
            case Tile.Chest or Tile.ChestWest or Tile.ChestEast: Layer(Sheet.Chest(tile), Color.White); break;
            default:
                if (tile.Bench() is var (station, level))
                {
                    Layer(Sheet.Bench(station, false), Color.White);
                    Layer(Sheet.Bench(station, true), Icons.TrimOf(station, level));
                    break;
                }
                Layer(Sheet.Rock(roll), isDeep || tile == Tile.Deepstone ? p.DeepRock : p.Rock);
                if (!tile.IsOre()) break;
                Layer(Sheet.Ore(roll), Sheet.OreColour(tile));
                Layer(Sheet.Glint(roll), Color.Lerp(Sheet.OreColour(tile), Color.White, 0.55f));
                break;
        }

        // Whatever is bigger than its square stands on the bottom of it, and as far to either side.
        void Layer(Rectangle from, Color ink) => batch.Draw(sheet.Texture, middle, from, Dim(ink, how.Shade), how.Turn, new Vector2(from.Width / 2f, from.Height - U / 2f), how.Scale, SpriteEffects.None, 0);
    }

    /// <summary>The leaves of a tree, over the top of its trunk.</summary>
    /// <param name="corner">World pixel at the top left of the picture.</param>
    public void DrawCrown(byte kind, int x, int top, in Palette p, Point corner)
    {
        var ink = p.LeafOf(kind);
        var roll = Noise.Hash(10, Land.Around(x), 0);
        var flip = (roll & 2) == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        // A little light and shade between neighbours, so a wood reads as trees and not a hedge.
        ink = Dim(ink, 0.84f + 0.16f * ((roll >> 3 & 7) / 7f));
        var where = new Vector2(x * U + U / 2 - Sheet.CrownWide / 2 - corner.X, top * U + 10 - Sheet.CrownTall - corner.Y + (kind == Trees.Cap ? 14 : 6));
        batch.Draw(sheet.Texture, where, Sheet.Crown(kind, roll), ink, 0, Vector2.Zero, 1, flip, 0);
    }

    /// <summary>One square of the trunk of a tree.</summary>
    public void DrawTrunk(byte kind, uint roll, Vector2 corner) => batch.Draw(sheet.Texture, corner, Sheet.Trunk(kind, roll), kind == Trees.Cactus ? Palette.Cactus : Color.White);

    /// <summary>A thin line along one side of a block, that turns with it.</summary>
    /// <param name="side">The way out through that side.</param>
    public void DrawEdge(Vector2 middle, in Pose pose, (int X, int Y) side, Color ink)
    {
        var (left, top) = (side.X > 0 ? U / 2 - 1 : -U / 2, side.Y > 0 ? U / 2 - 1 : -U / 2);
        var (wide, tall) = (side.X == 0 ? U : 1, side.Y == 0 ? U : 1);
        // A square of white two pixels across, stretched, and hung so that it goes round the middle of the block.
        var stretch = new Vector2(wide / 2f, tall / 2f);
        batch.Draw(sheet.Texture, middle, Sheet.White, ink, pose.Turn, new Vector2(-left / stretch.X, -top / stretch.Y), stretch * pose.Scale, SpriteEffects.None, 0);
    }

    public static Color Dim(Color c, float by) => new((int)(c.R * by), (int)(c.G * by), (int)(c.B * by), c.A);
}

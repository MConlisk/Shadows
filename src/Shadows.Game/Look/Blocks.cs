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
    /// <summary>For ground, which of the squares round it are open, a bit to each, going round from the one above.</summary>
    public int Open { get; init; }
    /// <summary>It is one of the rocks a long way down.</summary>
    public bool IsDeep { get; init; }
    /// <summary>It was cut and laid by somebody, and isn't as it grew.</summary>
    public bool IsLaid { get; init; }
}

/// <summary>Draws anything that can be built with, whether it is part of the land or on its way somewhere.</summary>
internal sealed class Blocks(SpriteBatch batch, Sheet sheet, Art art)
{
    private const int U = Sheet.Unit;
    private static readonly Color Oak = new(196, 148, 98), Gloom = new(70, 66, 80);

    /// <summary>In seconds, for whatever burns.</summary>
    public double Time { get; set; }

    /// <summary>Ground, or anything built, in one square.</summary>
    /// <param name="x">With the row, which part of a pattern it has, and which of the ways of drawing it for kinds that have several.</param>
    public void Draw(Tile tile, int x, int row, in Palette p, Vector2 middle, in Pose pose)
    {
        var (how, roll) = (pose, Noise.Hash(9, x, row));
        switch (tile)
        {
            case Tile.Wood: Piece(art.Wall("wall/planks", x, row), Oak); break;
            case Tile.Brick: Piece(art.Wall("wall/brick", x, row), Color.White); break;
            case Tile.BoundBrick:
                Piece(art.Wall("wall/brick", x, row), new Color(150, 156, 178));
                Layer(Sheet.Brick(true), Color.White * 0.55f);
                break;
            case Tile.OldStone: Piece(art.Wall("wall/old", x, row), Lift(p.OldStone, 1.1f)); break;
            case Tile.OldBrick: Piece(art.Wall("wall/stone", x, row), new Color(146, 116, 104)); break;
            case Tile.Spikes or Tile.DartThrower or Tile.FireVent or Tile.LooseStone:
                Piece(art.Wall("wall/old", x, row), Lift(p.OldStone, 1.1f));
                Layer(Sheet.Trap(tile), Color.White);
                break;
            case Tile.Lamp: Piece(how.IsOther ? art["torch/out"] : art[$"torch/{((int)(Time * 11) + (x * 5 + row * 3 & 15)) % 6}"], Color.White); break;
            case Tile.Ladder: Piece(art["ladder"], Color.White); break;
            case Tile.Glass: Piece(art["pane"], Color.White); break;
            case Tile.Door:
                if (how.IsOther) Layer(Sheet.Door(true), Color.White);
                else Piece(art["door"] with { X = art["door"].X + 2, Y = art["door"].Y + 14 + (row & 1) * 14, Width = Art.Unit, Height = Art.Unit }, Color.White);
                break;
            // It is thinner than a square, and is stood on along the top of it.
            case Tile.Platform: Piece(art["platform"], Color.White, isHung: true); break;
            case Tile.Cart: Layer(Sheet.Cart, Color.White); break;
            case Tile.Lava: Layer(Sheet.Lava(roll + (uint)(Time * 3)), Color.White); break;
            case Tile.Obsidian: Layer(Sheet.Obsidian(roll), Color.White); break;
            case Tile.ClaimStone: Piece(art["claim"], Color.White); break;
            case Tile.Chest: Piece(art["chest"], Color.White); break;
            case Tile.ChestWest: Piece(art["chest/west"], Color.White); break;
            case Tile.ChestEast: Piece(art["chest/east"], Color.White); break;
            case Tile.Stone when how.IsLaid: Piece(art.Wall("wall/stone", x, row), Lift(p.Rock, 1.4f)); break;
            default:
                if (tile.Bench() is var (station, level))
                {
                    DrawBench(station, level);
                    break;
                }
                Piece(art.Ground(tile, how.Open, x, row), InkOf(tile, p, how.IsDeep));
                if (tile == Tile.Turf && (how.Open & 1) != 0) DrawCover(tile, x, how.Open, p, middle, how);
                if (!tile.IsOre()) break;
                var vein = Sheet.OreColour(tile);
                Piece(art.Ore(roll), Lift(vein, 1.15f));
                break;
        }

        // Whatever is bigger than its square stands on the bottom of it, and as far to either side.
        void Layer(Rectangle from, Color ink) => batch.Draw(sheet.Texture, middle, from, Dim(ink, how.Shade), how.Turn, new Vector2(from.Width / 2f, from.Height - U / 2f), how.Scale, SpriteEffects.None, 0);

        void Piece(Rectangle from, Color ink, bool isHung = false) =>
            batch.Draw(art.Texture, middle, from, Dim(ink, how.Shade), how.Turn, new Vector2(from.Width / 2f, isHung ? Art.Unit / 2f : from.Height - Art.Unit / 2f), how.Scale * Art.Scale, SpriteEffects.None, 0);

        void DrawBench(Station station, int level)
        {
            Piece(art[station switch
            {
                Station.AdvancedBench => $"furnace/{(int)(Time * 9) % 6}",
                Station.WeaponBench => "anvil",
                Station.ArmorBench => "armoury",
                Station.BuilderBench => "sawmill/0",
                _ => "workbench",
            }], Color.White);
            // A plate on the front of it says how good it is.
            var (trim, at) = (Icons.TrimOf(station, level), middle + new Vector2(-1.5f, 0.5f));
            batch.Draw(sheet.Texture, at, Sheet.White, Color.Black * 0.6f, 0, Vector2.Zero, new Vector2(1.5f, 1.25f), SpriteEffects.None, 0);
            batch.Draw(sheet.Texture, at + new Vector2(0.5f), Sheet.White, trim, 0, Vector2.Zero, new Vector2(1, 0.75f), SpriteEffects.None, 0);
        }
    }

    /// <summary>What grows on top of a square, or lies there.</summary>
    /// <param name="open">Which of the squares round it are open.</param>
    public void DrawCover(Tile tile, int x, int open, in Palette p, Vector2 middle, in Pose pose) =>
        batch.Draw(art.Texture, middle, art.Cover(tile == Tile.Snow, (open & 64) != 0, (open & 4) != 0, x), Dim(CoverInk(tile, p), pose.Shade), pose.Turn, new Vector2(Art.Unit / 2f), pose.Scale * Art.Scale, SpriteEffects.None, 0);

    public static Color CoverInk(Tile tile, in Palette p) => tile == Tile.Snow ? Color.White : Lift(p.Grass, 1.2f);

    /// <summary>What colour ground is, in the greys it is drawn in. Those are dark inside it, so this is lighter than it looks there.</summary>
    public static Color InkOf(Tile tile, in Palette p, bool isDeep) => tile switch
    {
        Tile.Dirt or Tile.Turf => Lift(p.Earth, 1.34f),
        Tile.Ash => Lift(p.ColourOf(tile), 1.5f),
        Tile.Sand or Tile.Snow or Tile.Clay => p.ColourOf(tile),
        Tile.Bedrock => Gloom,
        _ => isDeep || tile == Tile.Deepstone ? Lift(p.DeepRock, 1.32f) : Lift(p.Rock, 1.24f),
    };

    /// <summary>The leaves and the wood of a tree, which is taller the more of its trunk there is.</summary>
    /// <param name="top">The highest row of its trunk.</param>
    /// <param name="ground">The first row under it.</param>
    /// <param name="corner">What is at the top left of the picture.</param>
    public void DrawTree(byte kind, int x, int top, int ground, in Palette p, Point corner)
    {
        var roll = Noise.Hash(10, Land.Around(x), 0);
        var tree = art.Tree(kind, ground - top, roll);
        // A little light and shade between neighbours, so a wood reads as trees and not a hedge.
        var shade = 0.86f + 0.14f * ((roll >> 3 & 7) / 7f);
        var flip = (roll & 2) == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        // One that is too tall for its trunk has more of itself in the ground, which is drawn after it.
        var sunk = Math.Clamp(tree.Tall - (ground - top + 3) * U, 0, kind == Trees.Willow ? 20 : 14);
        var foot = new Vector2(x * U + U / 2 - corner.X, ground * U - corner.Y + sunk + 1);
        Draw(tree.Wood, Color.White);
        if (tree.Leaf is { } leaf) Draw(leaf, Dim(Lift(p.LeafOf(kind), 1.25f), shade));

        void Draw(Rectangle from, Color ink) => batch.Draw(art.Texture, foot, from, ink, 0, new Vector2(from.Width / 2f, from.Height), Art.Scale, flip, 0);
    }

    /// <summary>A length of timber, which is what a trunk is once somebody has built with it.</summary>
    public void DrawPost(int row, Vector2 corner, Color ink)
    {
        var beam = art["beam"];
        batch.Draw(art.Texture, corner + new Vector2((U - beam.Width * Art.Scale) / 2, 0), new Rectangle(beam.X, beam.Y + (row & 1) * Art.Unit, beam.Width, Art.Unit), ink, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
    }

    /// <summary>A thin line along one side of a block, that turns with it.</summary>
    /// <param name="side">The way out through that side.</param>
    public void DrawEdge(Vector2 middle, in Pose pose, (int X, int Y) side, Color ink)
    {
        const float thin = Art.Scale;
        var (left, top) = (side.X > 0 ? U / 2 - thin : -U / 2f, side.Y > 0 ? U / 2 - thin : -U / 2f);
        var (wide, tall) = (side.X == 0 ? U : thin, side.Y == 0 ? U : thin);
        // A square of white two pixels across, stretched, and hung so that it goes round the middle of the block.
        var stretch = new Vector2(wide / 2f, tall / 2f);
        batch.Draw(sheet.Texture, middle, Sheet.White, ink, pose.Turn, new Vector2(-left / stretch.X, -top / stretch.Y), stretch * pose.Scale, SpriteEffects.None, 0);
    }

    public static Color Dim(Color c, float by) => new((int)(c.R * by), (int)(c.G * by), (int)(c.B * by), c.A);

    /// <summary>Lighter, but no lighter than there is.</summary>
    public static Color Lift(Color c, float by) => new((int)Math.Min(255, c.R * by), (int)Math.Min(255, c.G * by), (int)Math.Min(255, c.B * by), c.A);
}

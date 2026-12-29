using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// What the town is furnished with. All of it is only there to be looked at, and it stands behind everybody. The town is the
/// same for everyone and nobody can change it, so there is nothing about this that has to be sent or kept.
/// </summary>
internal static class Dressing
{
    /// <param name="Name">What it is called among the pictures of the land, or of what lives there.</param>
    /// <param name="At">Squares from the west end of its building to its middle.</param>
    /// <param name="Up">Squares from the street to the bottom of it.</param>
    internal readonly record struct Thing(string Name, float At, float Up = 0, bool IsFlipped = false);

    private static readonly Dictionary<Quarter, Thing[]> All = new()
    {
        [Quarter.Square] =
        [
            new("bush/1", 1.4f), new("flower/0", 2.6f), new("crates", 6.6f), new("barrel", 8.6f), new("statue", 12), new("flower/1", 9.9f), new("flower/0", 14.2f), new("bush/2", 15.4f),
            new("table", 21.6f), new("apples", 21.6f, 1.35f), new("cat/idle", 18.4f), new("basket", 23.4f),
        ],
        [Quarter.Lodge] =
        [
            new("window", 9, 3.6f), new("window", 17, 3.6f), new("table/laid", 9.4f), new("stool", 7.4f), new("stool", 11.4f), new("campfire", 16.4f), new("logs", 18.8f), new("shelf", 13, 2.6f),
            new("barrels", 24.2f), new("washing", 2.2f), new("herbs", 13, 5.2f), new("dog/idle", 20.6f, 0, true),
        ],
        [Quarter.Lamphouse] = [new("window", 6.6f, 2.4f), new("desk", 6.6f), new("barrel", 11.4f), new("sunflowers", 1.4f)],
        [Quarter.Storehouse] =
        [
            new("crates", 6.6f), new("barrels", 9.2f), new("shelf", 12, 2.6f), new("workbench", 19.6f), new("crate", 22, 0), new("crate", 6.4f, 8), new("barrel", 8, 8), new("barrels", 20.6f, 8), new("crates", 18.4f, 8),
            new("window", 9, 5), new("window", 19, 5), new("bucket", 24.6f), new("pumpkins", 2),
        ],
    };

    /// <summary>All of it, with where the middle of its foot is.</summary>
    public static IEnumerable<(string Name, float X, float Row, bool IsFlipped)> In(Town town) =>
        from front in town.Fronts from thing in All[front.Key] select (thing.Name, Land.Around(front.Value) + thing.At, town.Level - thing.Up, thing.IsFlipped);
}

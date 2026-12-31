using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// The cart in an old mine, and all it runs on. The land has the tunnels, but what moves is made of the same parts that
/// a builder's is, and is put there once: the first time that anybody comes near. From then on it is as anybody left it.
/// </summary>
internal static class MineWorks
{
    /// <summary>Columns from a mine that somebody has to be within for it to be made ready.</summary>
    public const int Near = 70;
    /// <summary>What was left in the cart. It is enough to go down and come up again a few times.</summary>
    private const int Coal = 12;
    /// <summary>Squares over the track that a button is.</summary>
    private const int Up = 2;

    private static readonly ((int Dx, int Dy), Tile)[] Cart = [((0, 0), Tile.Cart), ((-1, 0), Tile.Cart), ((1, 0), Tile.Cart), ((0, -1), Tile.Lamp)];

    /// <summary>Lays the track, wires a button to each place there is to stop, and sets the cart down at the top.</summary>
    public static void Start(Lands lands, ChestBook chests, Site mine)
    {
        var (id, track, stops) = (mine.Dimension, mine.Track.ToArray(), mine.Stops.ToHashSet());
        var first = track.First(s => stops.Contains(s.X));
        // Whoever got in from the side before this may have dug some of it away, and a cart can't run on nothing.
        if (track.Any(s => lands.InSite(id, s)?.IsOpen() != true || lands.InSite(id, s with { Row = s.Row + 1 })?.IsSolid() != true)) return;
        foreach (var at in track)
        {
            var isStop = stops.Contains(at.X);
            lands.Fit(id, at.X, at.Row, Fitting.Of(Part.GroundTrack, hasWire: isStop));
            for (var up = 1; isStop && up <= Up; up++) lands.Fit(id, at.X, at.Row - up, Fitting.Of(up == Up ? Part.Button : Part.None, hasWire: true));
        }
        if (Cart.Any(p => !IsFree(first.X + p.Item1.Dx, p.Item1.Dy))) return;
        var cart = lands.Build(MachineKind.Cart, id, first, Cart);
        chests.On(cart, Machine.First, first).Add(Tile.Coal, Coal);

        bool IsFree(int x, int dy) => Array.Find(track, s => s.X == Land.Around(x)) is { Row: > 0 } on && lands.At(id, x)[on.Row + dy].IsOpen();
    }
}

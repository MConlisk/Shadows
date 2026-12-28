using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>One block of a machine as it is this moment.</summary>
/// <param name="Middle">In squares.</param>
/// <param name="IsResting">It fills a square of the land, which is lit and stood on like any other.</param>
internal readonly record struct Carried(Machine Machine, (int Dx, int Dy) Off, Tile Tile, (double X, double Row) Middle, Pose Pose, bool IsResting)
{
    /// <summary>The square that most of it is in.</summary>
    public Spot Square => new((int)Math.Floor(Middle.X), (int)Math.Floor(Middle.Row));

    /// <summary>The square to remember it in. A wheel caught halfway round doesn't fit any squares, so it is the nearest quarter of the way that counts.</summary>
    public Spot Rest
    {
        get
        {
            if (!Machine.IsPinned) return Square;
            var (sin, cos) = Math.SinCos(Pose.Turn);
            var quarter = Math.Round(Pose.Turn / (MathF.PI / 2)) * (Math.PI / 2);
            var (to, along) = Math.SinCos(quarter);
            // From where it is back to the pin, and out again.
            var x = Middle.X - (Off.Dx * cos - Off.Dy * sin) + Off.Dx * along - Off.Dy * to;
            var row = Middle.Row - (Off.Dx * sin + Off.Dy * cos) + Off.Dx * to + Off.Dy * along;
            return new((int)Math.Floor(x), (int)Math.Floor(row));
        }
    }
}

/// <summary>Draws what makes buildings work: the parts on the walls, the wire between them, and whatever they set moving.</summary>
internal sealed class Works(SpriteBatch batch, Sheet sheet, Blocks blocks, Vision vision)
{
    private const int U = Sheet.Unit;
    /// <summary>How thin something is when it is edge on.</summary>
    private const float EdgeOn = 0.25f;

    private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private static readonly Color Rail = new(200, 206, 216), Sleeper = new(112, 82, 56), Copper = new(236, 136, 72), Live = new(255, 238, 150);

    private readonly List<Carried> _carried = [];
    private readonly Dictionary<Circuit, bool> _live = [];
    private readonly HashSet<DimensionId> _inSight = [];
    private readonly List<(int X, int Y, Fitting Fitting)> _engines = [];

    /// <summary>Works out where every block of every machine is that could be in sight.</summary>
    public IReadOnlyList<Carried> Find(Journey journey, Lands lands, int left, int wide)
    {
        _carried.Clear();
        _live.Clear();
        _inSight.Clear();
        var body = journey.Body;
        for (var x = left; x < left + wide; x++) _inSight.Add(journey.Curtain.At(x));
        foreach (var id in _inSight) foreach (var machine in lands.Machines.In(id)) Find(machine, lands.LayoutOf(id));
        return _carried;

        void Find(Machine machine, Layout layout)
        {
            var (motion, kind) = (machine.Motion, machine.Kind);
            var isEdgeOn = kind == MachineKind.Gate && motion.IsTurned;
            // Slow to start and slow to stop, whatever the rules say about when it is round. What spins goes all the way round, and evenly.
            var round = machine.RunsOnTrack ? 0 : machine.Spins ? (float)motion.Progress * 4 : (float)(motion.Progress * motion.Progress * (3 - 2 * motion.Progress));
            var turn = machine.IsPinned ? motion.Way * round * MathF.PI / 2 : 0;
            var across = machine.IsPinned || machine.RunsOnTrack ? 1 : MathF.Cos(round * MathF.PI / 2);
            var squeeze = Math.Max(EdgeOn, Math.Abs(across));
            // Past edge on, what was on one side of where it hangs is on the other.
            var (over, down) = machine.IsUpright ? (across < 0 ? -squeeze : squeeze, 1f) : (1f, across < 0 ? -squeeze : squeeze);
            var pose = new Pose { Turn = turn, Scale = machine.IsUpright ? new(squeeze, 1) : new(1, squeeze), Shade = 0.72f + 0.28f * squeeze };
            foreach (var (off, tile) in machine.Pieces)
            {
                var (x, row) = machine.RunsOnTrack ? machine.PlaceOf(off, layout) : machine.IsPinned
                    ? (motion.At.X + off.Dx * Math.Cos(turn) - off.Dy * Math.Sin(turn), motion.At.Row + off.Dx * Math.Sin(turn) + off.Dy * Math.Cos(turn))
                    : (motion.At.X + off.Dx * (double)over, motion.At.Row + off.Dy * (double)down);
                // The lap of the world that is in sight.
                x = body.X + Land.Between(body.X, x + 0.5);
                if (x < left - 1 || x > left + wide + 1 || journey.Curtain.At((int)Math.Floor(x)) != machine.Dimension) continue;
                _carried.Add(new(machine, off, tile, (x, row + 0.5), pose, motion.IsSettled && !isEdgeOn));
            }
        }
    }

    /// <summary>Everything on the walls and the ground but the walls themselves, which are drawn with the land.</summary>
    public void DrawParts(Journey journey, View view, int left, int top, int wide, int tall, double time)
    {
        _engines.Clear();
        for (var x = left; x < left + wide; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = Math.Max(0, top); row < top + tall; row++)
            {
                var fitting = column.FittingAt(row);
                if (fitting.Part == Part.None || vision[x, row] <= 0) continue;
                var (px, py) = (x * U - view.Corner.X, row * U - view.Corner.Y);
                switch (fitting.Part)
                {
                    case Part.WallTrack:
                        for (var n = 0; n < Sides.Length; n++)
                            if (IsJoined(journey, column, x + Sides[n].X, row + Sides[n].Y, Part.WallTrack))
                                batch.Draw(sheet.Texture, new Vector2(px + U / 2, py + U / 2), Sheet.TrackArm, Color.White, n * MathF.PI / 2, new Vector2(U / 2), 1, SpriteEffects.None, 0);
                        batch.Draw(sheet.Texture, new Vector2(px, py), Sheet.TrackHub, Color.White);
                        break;
                    case Part.GroundTrack:
                        DrawRail(journey, column, x, row, px, py, -1);
                        DrawRail(journey, column, x, row, px, py, 1);
                        break;
                    case Part.FloorRotator or Part.FloorSpinner:
                        // Upside down where it is the ceiling that holds it.
                        var hangs = !column[row + 1].IsSolid() && column[row - 1].IsSolid();
                        batch.Draw(sheet.Texture, new Vector2(px, py), Sheet.Of(fitting.Part, false), Color.White, 0, Vector2.Zero, 1, hangs ? SpriteEffects.FlipVertically : SpriteEffects.None, 0);
                        break;
                    case Part.Grinder:
                    case var generator when generator.IsGenerator():
                        // Wider than its square, so whatever is on either side has to be there first.
                        _engines.Add((px, py, fitting));
                        break;
                    default:
                        batch.Draw(sheet.Texture, new Vector2(px, py), Sheet.Of(fitting.Part, fitting.IsOn), Color.White);
                        if (fitting.Part.IsDetector()) Box(px + 3, py + 3, 2, 2, Blocks.Dim(Sheet.LensOf(fitting.Part), fitting.IsOn ? 1 : 0.5f));
                        break;
                }
            }
        }
        foreach (var (px, py, fitting) in _engines)
        {
            var turn = !fitting.IsOn ? 0 : (float)(time * fitting.Part switch { Part.WindGenerator => 5, Part.WaterWheel => 1.6, _ => 3 } % Math.Tau);
            Icons.DrawEngine(batch, sheet, fitting.Part, new Vector2(px - U / 2, py - U), turn);
            if (fitting is not { Part: Part.Burner, IsOn: true }) continue;
            for (var n = 0; n < 4; n++)
            {
                var rise = (float)((time * 0.45 + n * 0.25) % 1);
                var size = 2 + (int)(rise * 3);
                Box(px + 8 - size / 2 + (int)MathF.Round(MathF.Sin((float)time * 1.3f + n * 1.7f) * 2 * rise), py - U - size - (int)(rise * 16), size, size, new Color(150, 150, 162) * (0.55f * (1 - rise)));
            }
        }
    }

    /// <summary>All the blocks that were found, with an edge wherever one of them has nothing beside it.</summary>
    public void DrawMachines(Journey journey, View view, Func<DimensionId, Palette> paletteOf, Func<Spot, bool> isAjar)
    {
        var body = journey.Body;
        var underfoot = _carried.Find(c => c is { IsResting: false, Machine.RunsOnTrack: true } && c.Tile.IsSolid() && Math.Abs(c.Middle.Row - 0.5 - body.Feet) < 0.02 && Math.Abs(c.Middle.X - body.X) < 1).Machine;
        foreach (var piece in _carried)
        {
            if (!IsSeen(piece)) continue;
            var (machine, (dx, dy), tile) = (piece.Machine, piece.Off, piece.Tile);
            // Whatever you ride keeps still under you: rounded by itself, it would shake as the two of you went along.
            var x = machine == underfoot ? Math.Floor(body.X * U) + Math.Round((piece.Middle.X - body.X) * U) : machine.RunsOnTrack ? Math.Floor((piece.Middle.X - 0.5) * U) + U / 2 : piece.Middle.X * U;
            var y = machine.RunsOnTrack ? Math.Round((piece.Middle.Row - 0.5) * U) + U / 2 : piece.Middle.Row * U;
            var middle = new Vector2((float)(x - view.Corner.X), (float)(y - view.Corner.Y));
            var pose = tile == Tile.Door ? piece.Pose with { IsOther = isAjar(new Spot((int)Math.Floor(piece.Middle.X), (int)Math.Floor(piece.Middle.Row))) } : piece.Pose;
            blocks.Draw(tile, Noise.Hash(9, dx, dy + 512), dx, paletteOf(machine.Dimension), middle, pose);
            if (!tile.IsSolid() || pose.IsOther) continue;
            foreach (var side in Sides)
                if (!(machine.Pieces.TryGetValue((dx + side.X, dy + side.Y), out var next) && next.IsSolid()))
                    blocks.DrawEdge(middle, pose, side, side.Y < 0 ? Color.White * 0.14f : Color.Black * 0.34f);
        }
        // The pin that a bridge or a wheel turns on goes through the front of it.
        foreach (var piece in _carried)
            if (piece.Machine.IsPinned && piece.Off == (0, 0) && IsSeen(piece))
                batch.Draw(sheet.Texture, new Vector2((float)(piece.Middle.X * U - 2 - view.Corner.X), (float)(piece.Middle.Row * U - 2 - view.Corner.Y)), Sheet.Pin, Color.White);
    }

    private bool IsSeen(in Carried piece) => vision[piece.Square.X, piece.Square.Row] > 0;

    /// <summary>What a button or a detector shows in the dark while it is doing something, and the fire in a burner.</summary>
    public void DrawGlow(Journey journey, View view, int left, int top, int wide, int tall, double time)
    {
        for (var x = left; x < left + wide; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = Math.Max(0, top); row < top + tall; row++)
            {
                if (column.FittingAt(row) is not { IsOn: true } on || !column[row].IsOpen() || vision[x, row] is not (> 0 and var seen)) continue;
                var (px, py) = (x * U - view.Corner.X, row * U - view.Corner.Y);
                if (on.Part.IsSwitch()) Box(px + 3, py + 3, 2, 2, Sheet.LensOf(on.Part) * seen);
                else if (on.Part == Part.SolarPanel) Box(px + 3, py + 4, 2, 1, Sheet.LensOf(Part.Button) * seen);
                else if (on.Part == Part.Burner)
                {
                    Box(px, py + 1, 4, 3, new Color(236, 112, 44) * seen);
                    for (var n = 0; n < 4; n++) Box(px + n, py + 4 - (1 + (int)(Noise.Unit(17, n, (int)(time * 9)) * 2.99f)), 1, 2, new Color(255, 206, 96) * seen);
                }
            }
        }
    }

    /// <summary>
    /// The wire, over everything and never in the dark, for whoever has a cutter in hand. Within reach of it they find what
    /// runs through a wall or under a floor as well.
    /// </summary>
    public void DrawWires(Journey journey, Lands lands, View view, int left, int top, int wide, int tall, double time)
    {
        var beat = 0.8f + 0.2f * MathF.Sin((float)time * 6);
        for (var x = left; x < left + wide; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = Math.Max(0, top); row < top + tall; row++)
            {
                var fitting = column.FittingAt(row);
                if (!fitting.HasWire || (vision[x, row] <= 0 && !journey.Near(new Spot(x, row)))) continue;
                var (px, py) = (x * U + 3 - view.Corner.X, row * U + 3 - view.Corner.Y);
                var ink = IsLive(lands.LayoutOf(column.Dimension), new Spot(x, row)) ? Live * beat : Copper;
                foreach (var (dx, dy) in Sides)
                {
                    if (journey.ColumnAt(x + dx) is var next && (next.Dimension != column.Dimension || !next.FittingAt(row + dy).HasWire)) continue;
                    // Out as far as the edge of the square. The other half of it is drawn from the other side.
                    var (from, wideness, tallness) = (new Point(px + (dx < 0 ? -3 : dx > 0 ? 2 : 0), py + (dy < 0 ? -3 : dy > 0 ? 2 : 0)), dx == 0 ? 2 : 3, dy == 0 ? 2 : 3);
                    Box(from.X - (dx == 0 ? 1 : 0), from.Y - (dy == 0 ? 1 : 0), wideness + (dx == 0 ? 2 : 0), tallness + (dy == 0 ? 2 : 0), Color.Black * 0.3f);
                    Box(from.X, from.Y, wideness, tallness, ink);
                }
                Box(px, py, 2, 2, ink);
                // A knot wherever it is tied to something that it does something for.
                if (fitting.Part == Part.None && column[row] != Tile.Lamp) continue;
                Box(px - 2, py - 2, 6, 6, Color.Black * 0.55f);
                Box(px - 1, py - 1, 4, 4, ink);
            }
        }
    }

    private bool IsLive(Layout layout, Spot at)
    {
        if (layout.CircuitAt(at) is not { } circuit) return false;
        if (!_live.TryGetValue(circuit, out var isOn)) _live[circuit] = isOn = layout.IsOn(at);
        return isOn;
    }

    /// <summary>Half a square of rail one way from its middle, up or down to wherever the next of it is, or to a stop.</summary>
    private void DrawRail(Journey journey, Column column, int x, int row, int px, int py, int way)
    {
        int? step = null;
        foreach (var s in new[] { 0, -1, 1 }) if (IsJoined(journey, column, x + way, row + s, Part.GroundTrack)) step ??= s;
        for (var n = 0; n < U / 2; n++)
        {
            var (at, down) = (px + (way > 0 ? U / 2 + n : U / 2 - 1 - n), py + 6 + (int)MathF.Floor((step ?? 0) * (n + 0.5f) + 0.5f));
            if (n is 1 or 2) Box(at, down + 1, 1, 1, Sleeper);
            Box(at, down, 1, 1, Rail);
        }
        if (step is null) Box(px + (way > 0 ? U - 2 : 0), py + 3, 2, 4, Sleeper);
    }

    private static bool IsJoined(Journey journey, Column from, int x, int row, Part part) =>
        journey.ColumnAt(x) is var column && column.Dimension == from.Dimension && column.FittingAt(row).Part == part;

    private void Box(int x, int y, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(x, y, wide, tall), Sheet.White, ink);
}

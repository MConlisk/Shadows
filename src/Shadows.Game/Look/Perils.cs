using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Light = System.Numerics.Vector3;

namespace Shadows.Game.Look;

/// <summary>Draws whatever a trap is up to, and all that is in the air. A trap about to go off always shows it.</summary>
internal sealed class Perils(SpriteBatch batch, Sheet sheet, Vision vision)
{
    private const int U = Sheet.Unit;
    private static readonly Light Fire = new(1.5f, 0.78f, 0.3f);
    /// <summary>What a ghast gives off, and what it throws.</summary>
    public static readonly Light Cold = new(0.34f, 0.66f, 0.86f);
    private static readonly Color Steel = new(206, 212, 224), Haft = new(156, 112, 70), Feather = new(226, 222, 210), Brass = new(240, 176, 96), Dust = new(176, 168, 156);
    private readonly List<(Snare What, int X, Tile Kind)> _snares = [];

    /// <summary>Finds which of the traps there are that can be seen from here.</summary>
    public void Find(Journey journey, IReadOnlyList<Snare>? snares)
    {
        _snares.Clear();
        foreach (var snare in snares ?? [])
        {
            var x = journey.Body.Column + Land.Between(journey.Body.Column, snare.At.X);
            if (journey.Curtain.At(x) == snare.Dimension && journey.ColumnAt(x)[snare.At.Row] is var kind && kind.IsTrap()) _snares.Add((snare, x, kind));
        }
    }

    /// <summary>The light of any fire.</summary>
    public IEnumerable<(int X, int Row, Light Glow)> Lights =>
        from s in _snares where s.Kind == Tile.FireVent && s.What.Phase != TrapPhase.Spent
        select (s.X, s.What.At.Row - 2, s.What.Phase == TrapPhase.Sprung ? Fire : Fire * (0.4f * s.What.Share));

    /// <summary>The light of whatever burns in the air.</summary>
    public IEnumerable<(int X, int Row, Light Glow)> LightsOf(Journey journey, IEnumerable<Flight> flights) =>
        from f in flights where f.Kind == MissileKind.ColdFire && Sight.Between(journey.Curtain.At((int)Math.Floor(f.X)), f.Dimension) > 0 select ((int)Math.Floor(f.X), (int)Math.Floor(f.Row), Cold);

    /// <summary>Spikes, and the dust before a stone comes down. People stand in front of those.</summary>
    public void DrawTraps(View view, double time)
    {
        foreach (var (snare, x, kind) in _snares)
        {
            var (px, py) = (x * U - view.Corner.X, snare.At.Row * U - view.Corner.Y);
            var isEarly = snare.Phase == TrapPhase.Stirring;
            switch (kind)
            {
                case Tile.Spikes when vision[x, snare.At.Row - 1] > 0:
                    var up = snare.Phase switch
                    {
                        TrapPhase.Stirring => 2 + ((int)(time * 30) & 1),
                        TrapPhase.Sprung => U,
                        _ => (int)Math.Ceiling(U * (1 - snare.Share)),
                    };
                    var points = Sheet.Spikes;
                    batch.Draw(sheet.Texture, new Vector2(px, py - up), points with { Height = up }, Color.White);
                    break;
                case Tile.DartThrower when isEarly && vision[x, snare.At.Row] > 0:
                    batch.Draw(sheet.Texture, new Rectangle(px + 2, py + 2, 4, 4), Sheet.White, Brass * (0.35f + 0.65f * snare.Share));
                    break;
                case Tile.LooseStone when isEarly && vision[x, snare.At.Row + 1] > 0:
                    batch.Draw(sheet.Texture, new Vector2(px + ((int)(time * 40) & 1), py + 1), Sheet.LooseStone, Color.White);
                    for (var n = 0; n < 6; n++)
                    {
                        var fall = (float)((time * 1.9 + n * 0.37) % 1);
                        batch.Draw(sheet.Texture, new Rectangle(px + n * 5 % U, py + U + (int)(fall * 3 * U), 1, 1), Sheet.White, Dust * (1 - fall));
                    }
                    break;
            }
        }
    }

    /// <summary>Everything that is on its way through the air, but for what burns there.</summary>
    public void DrawFlights(Journey journey, IEnumerable<Flight> flights, View view)
    {
        foreach (var flight in flights)
        {
            var (x, row) = ((int)Math.Floor(flight.X), (int)Math.Floor(flight.Row));
            if (flight.Kind == MissileKind.ColdFire || vision[x, row] <= 0 || Sight.Between(journey.Curtain.At(x), flight.Dimension) is not (> 0 and var clarity)) continue;
            var at = new Vector2((float)(flight.X * U) - view.Corner.X, (float)(flight.Row * U) - view.Corner.Y);
            var way = MathF.Atan2((float)flight.SpeedY, (float)flight.SpeedX);
            switch (flight.Kind)
            {
                case MissileKind.Rock:
                    batch.Draw(sheet.Texture, at, Sheet.Boulder, Color.White * clarity, (float)flight.Row * 0.4f, new Vector2(U / 2f), 1.1f, SpriteEffects.None, 0);
                    break;
                case MissileKind.Arrow:
                    Stick(-10, 10, 1, Haft);
                    Stick(-11, 3, 3, Feather);
                    Stick(-1, 3, 2, Steel);
                    break;
                default:
                    Stick(-6, 6, 1, Steel);
                    Stick(-7, 2, 3, Brass);
                    break;
            }

            // So many pixels along the way it is going, from so many past its point.
            void Stick(float from, float length, float thick, Color ink) =>
                batch.Draw(sheet.Texture, at, Sheet.White, ink * clarity, way, new Vector2(-from / length * 2, 1), new Vector2(length, thick) / 2, SpriteEffects.None, 0);
        }
    }

    /// <summary>What ghasts throw: a ball of cold fire, with a tail of it behind.</summary>
    public void DrawColdFire(Journey journey, IEnumerable<Flight> flights, View view, double time)
    {
        foreach (var flight in flights)
        {
            var x = (int)Math.Floor(flight.X);
            if (flight.Kind != MissileKind.ColdFire || vision[x, (int)Math.Floor(flight.Row)] <= 0 || Sight.Between(journey.Curtain.At(x), flight.Dimension) is not (> 0 and var clarity)) continue;
            var at = new Vector2((float)(flight.X * U) - view.Corner.X, (float)(flight.Row * U) - view.Corner.Y);
            var way = Vector2.Normalize(new((float)flight.SpeedX, (float)flight.SpeedY));
            for (var n = 11; n >= 0; n--)
            {
                var flutter = MathF.Sin((float)time * 23 + n * 1.9f) * n * 0.22f;
                var size = Math.Max(1, (int)MathF.Round(6.5f - n * 0.5f));
                var spot = at - way * (n * 1.7f) + new Vector2(-way.Y, way.X) * flutter;
                batch.Draw(sheet.Texture, new Rectangle((int)MathF.Round(spot.X - size / 2f), (int)MathF.Round(spot.Y - size / 2f), size, size), n < 3 ? Sheet.Disc : Sheet.White, Color.Lerp(new Color(196, 246, 255), new Color(70, 96, 214), n / 11f) * (clarity * (0.9f - 0.07f * n)));
            }
            batch.Draw(sheet.Texture, new Rectangle((int)MathF.Round(at.X) - 1, (int)MathF.Round(at.Y) - 1, 3, 3), Sheet.White, Color.White * clarity);
        }
    }

    /// <summary>Fire, which is as bright as it is wherever it is.</summary>
    public void DrawFire(View view, double time)
    {
        foreach (var (snare, x, kind) in _snares)
        {
            if (kind != Tile.FireVent) continue;
            var (px, py) = (x * U - view.Corner.X, snare.At.Row * U - view.Corner.Y);
            var tall = snare.Phase switch
            {
                TrapPhase.Stirring => 0.2f + 0.6f * snare.Share,
                TrapPhase.Sprung => Snare.Flames * Math.Min(1, Math.Min(snare.Share * 7, (1 - snare.Share) * 6 + 0.2f)),
                _ => 0,
            };
            for (var n = 0; n < (snare.Phase == TrapPhase.Sprung ? 46 : 9); n++)
            {
                if (tall <= 0) break;
                // Each lick starts wide and bright, and goes up narrower and redder until it is gone.
                var rise = (float)((time * (2.2 + n % 5 * 0.3) + n * 0.618) % 1);
                var (up, size) = (rise * tall * U, Math.Max(1, (int)MathF.Round(3.6f * (1 - rise))));
                var side = MathF.Sin((float)time * 9 + n * 2.4f) * (1 + 2.2f * rise) + (n * 7 % 7 - 3) * 0.8f * (1 - 0.5f * rise);
                if (vision[x, snare.At.Row - 1 - (int)(up / U)] <= 0) continue;
                var ink = rise < 0.35f ? Color.Lerp(new Color(255, 246, 190), new Color(255, 190, 70), rise / 0.35f) : Color.Lerp(new Color(255, 190, 70), new Color(206, 60, 30), (rise - 0.35f) / 0.65f);
                batch.Draw(sheet.Texture, new Rectangle(px + U / 2 + (int)side - size / 2, py - (int)up - size, size, size + 1), Sheet.White, ink * (0.95f - 0.6f * rise));
            }
        }
    }
}

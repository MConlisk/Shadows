using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>Beasts, and bandits with bows: whatever comes out of the packs all in one piece.</summary>
internal sealed class Herds : IDisposable
{
    /// <summary>A picture of an archer, and how many there are of each of the things they do.</summary>
    private const int Bow = 64, Bows = 11, Loosed = 8;
    private const int Coats = 3;
    /// <summary>How far off the ground a slime is already in each of the pictures of it hopping.</summary>
    private static readonly int[] Hops = [0, 0, 6, 10, 12, 10, 6, 0];

    private readonly Pieces _all;
    private readonly SpriteBatch _batch;
    private readonly Texture2D _black, _shine;

    public Herds(GraphicsDevice device, SpriteBatch batch)
    {
        (_all, _batch) = (new Pieces(device, "life"), batch);
        (_black, _shine) = Tainted(device);
    }

    /// <summary>Whether there are pictures of them here.</summary>
    public static bool Has(BeastKind kind) => kind is BeastKind.Tusker or BeastKind.Snail or BeastKind.Slime or BeastKind.Wisp or BeastKind.Gloamhound or BeastKind.BanditArcher;

    /// <param name="foot">The middle of its feet.</param>
    /// <param name="shines">Only what can be seen of it in the dark.</param>
    public void Draw(Sighting who, double speed, Vector2 foot, Color ink, double time, bool shines = false)
    {
        var (id, isMoving, onward) = (who.Id, Math.Abs(speed) > 0.5, who.X * who.Facing);
        var idle = (int)(time * 6 + id * 1.7);
        switch (who.Kind)
        {
            case BeastKind.Tusker when !shines:
                var isCharging = Math.Abs(speed) > 8;
                One($"boar/{id % Coats}/{(isCharging ? "run" : isMoving ? "walk" : "idle")}", 48, isMoving ? (int)Math.Floor(onward * (isCharging ? 1.3 : 2)) : idle, false);
                break;
            case BeastKind.Snail when !shines:
                // Anything faster than that isn't walking.
                if (Math.Abs(speed) > 6 || !who.Grounded) One("snail/roll", 24, (int)Math.Floor(-onward * 1.4), true);
                else One("snail/walk", 48, isMoving ? (int)Math.Floor(onward * 2.5) : 0, false);
                break;
            case BeastKind.Slime when !shines:
                if (who.Grounded && !isMoving) One($"slime/{id % Coats}/idle", 32, idle, true);
                // The land takes it up and down already, and these do that as well.
                else
                {
                    var hop = who.Grounded ? 1 : 2 + (int)(time * 12) % 5;
                    One($"slime/{id % Coats}/hop", 32, hop, true, Hops[hop]);
                }
                break;
            case BeastKind.Wisp: One("wisp", 32, idle * 3 / 2, true); break;
            case BeastKind.Gloamhound:
                var (name, frame) = (isMoving || !who.Grounded ? "run" : "idle", !who.Grounded ? 3 : isMoving ? (int)Math.Floor(onward * 1.5) : idle);
                One($"hound/{id % 2}/{name}{(shines ? "/eye" : "")}", 32, frame, true);
                break;
            case BeastKind.BanditArcher:
                if (shines && !who.IsCorrupted) break;
                // Drawn and held, and let go when it goes.
                var (row, column) = who.Swing < 1 ? (1, Loosed + Math.Min(2, (int)(who.Swing * 6))) : isMoving ? (2, ((int)Math.Floor(onward * 1.9) % 8 + 8) % 8) : (1, 5 + (int)(time * 3 + id) % 3);
                var sheet = _all[$"archer/{id % Coats}"];
                var cell = new Rectangle(column * Bow, row * Bow, Bow, Bow);
                if (who.IsCorrupted) Put(shines ? _shine : _black, cell, 27, true);
                else Put(_all.Texture, cell with { X = cell.X + sheet.X, Y = cell.Y + sheet.Y }, 27, true);
                break;
        }

        void One(string row, int wide, int nth, bool facesEast, int down = 0) => Put(_all.Texture, _all.One(row, wide, nth), wide / 2, facesEast, down);

        void Put(Texture2D picture, Rectangle at, int middle, bool facesEast, int down = 0)
        {
            var isTurned = who.Facing < 0 == facesEast;
            _batch.Draw(picture, foot, at, ink, 0, new Vector2(isTurned ? at.Width - middle : middle, at.Height - down), Art.Scale, isTurned ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }
    }

    /// <summary>Something in a corner of the town that lives there.</summary>
    public void DrawPet(string name, Vector2 foot, bool isTurned, Color ink, double time)
    {
        var from = _all.One(name, 32, (int)(time * 5));
        _batch.Draw(_all.Texture, foot, from, ink, 0, new Vector2(16, from.Height), Art.Scale, isTurned ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    /// <summary>An arrow on its way, with its point where it has got to.</summary>
    public void DrawArrow(Vector2 at, float way, Color ink)
    {
        var from = _all["arrow"];
        _batch.Draw(_all.Texture, at, from, ink, way, new Vector2(from.Width - 1, from.Height / 2f), Art.Scale, SpriteEffects.None, 0);
    }

    public void Dispose()
    {
        _all.Dispose();
        _black.Dispose();
        _shine.Dispose();
    }

    /// <summary>What the corruption makes of an archer, whatever they wore before it did.</summary>
    private (Texture2D Black, Texture2D Shine) Tainted(GraphicsDevice device)
    {
        var from = _all["archer/0"];
        var plain = new Color[from.Width * from.Height];
        _all.Texture.GetData(0, from, plain, 0, plain.Length);
        var (all, bright) = (new Color[plain.Length], new Color[plain.Length]);
        for (var cell = 0; cell < Bows * from.Height / Bow; cell++)
        {
            var corner = cell / Bows * Bow * from.Width + cell % Bows * Bow;
            var one = new Color[Bow * Bow];
            for (var n = 0; n < one.Length; n++) one[n] = plain[corner + n / Bow * from.Width + n % Bow];
            // The top of the helmet, and not of the bow, which is further east.
            var top = Enumerable.Range(0, Bow).FirstOrDefault(y => Enumerable.Range(14, 18).Any(x => one[y * Bow + x].A > 90), -1);
            if (top < 0) continue;
            var isUp = top < 30;
            Taint.Thorn[] thorns = isUp ? [new(22, top + 4, -0.5f, -1, 9), new(28, top + 4, 0.45f, -1, 9), new(17, top + 18, -1, -0.9f, 9), new(17, top + 24, -1, -0.4f, 8)] : [];
            var (black, shine) = Taint.Of(one, Bow, 5, 6, thorns, isUp ? new Rectangle(25, top + 7, 4, 2) : default);
            for (var n = 0; n < one.Length; n++) (all[corner + n / Bow * from.Width + n % Bow], bright[corner + n / Bow * from.Width + n % Bow]) = (black[n], shine[n]);
        }
        var pictures = (Black: new Texture2D(device, from.Width, from.Height), Shine: new Texture2D(device, from.Width, from.Height));
        pictures.Black.SetData(all);
        pictures.Shine.SetData(bright);
        return pictures;
    }
}

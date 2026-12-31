using Microsoft.Xna.Framework;

namespace Shadows.Game.Look;

/// <summary>
/// What hangs over somebody's head: a name, how hurt they are, a key that does something with them. It is found out while the
/// land is drawn, and drawn after, on the glass, or it would be as coarse as the land is.
/// </summary>
internal sealed class Tags
{
    /// <param name="At">In units of the picture of the land, and then so many of the glass up from there.</param>
    private readonly record struct Tag(Vector2 At, int Up, string Words, Color Ink, bool IsKey, float? Health);

    private readonly List<Tag> _all = [];

    public void Clear() => _all.Clear();

    public void Say(Vector2 at, int up, string words, Color ink) => _all.Add(new(at, up, words, ink, false, null));

    public void Hang(Vector2 at, int up, string key) => _all.Add(new(at, up, key, Pen.Lit, true, null));

    public void Show(Vector2 at, float health, float clarity) => _all.Add(new(at, 5, "", Color.White * clarity, false, health));

    public void Draw(Glass glass, Pen pen, View view)
    {
        if (_all.Count == 0) return;
        List<Point> keys = [];
        glass.Begin();
        foreach (var (at, up, words, ink, isKey, health) in _all)
        {
            var (x, y) = ((int)glass.Over(view, at).X, (int)glass.Over(view, at).Y - up);
            if (health is { } share)
            {
                pen.Box(x - 12, y, 24, 4, Color.Black * (0.65f * ink.A / 255f));
                pen.Box(x - 11, y + 1, (int)Math.Ceiling(22 * share), 2, Pen.Bad * (ink.A / 255f));
            }
            else if (!isKey) pen.Centred(words, x, y, ink, Pen.Small);
            else
            {
                // One key above another where two things can be done in the same place.
                while (keys.Any(k => Math.Abs(k.X - x) < 13 && Math.Abs(k.Y - y) < 15)) y -= 15;
                keys.Add(new Point(x, y));
                pen.Key(words, x - 6, y - 1);
            }
        }
        pen.Batch.End();
    }
}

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
    private readonly List<Point> _keys = [];

    public void Clear() => _all.Clear();

    public void Say(Vector2 at, int up, string words, Color ink) => _all.Add(new(at, up, words, ink, false, null));

    public void Hang(Vector2 at, int up, string key) => _all.Add(new(at, up, key, Pen.Lit, true, null));

    public void Show(Vector2 at, float health, float clarity) => _all.Add(new(at, 5, "", Color.White * clarity, false, health));

    public void Draw(Glass glass, Pen pen, View view)
    {
        if (_all.Count == 0) return;
        var keys = _keys;
        keys.Clear();
        glass.Begin();
        foreach (var (at, up, words, ink, isKey, health) in _all)
        {
            var over = glass.Over(view, at);
            var (x, y) = ((int)over.X, (int)over.Y - up);
            if (health is { } share)
            {
                pen.Box(x - 12, y, 24, 4, Color.Black * (0.65f * ink.A / 255f));
                pen.Box(x - 11, y + 1, (int)Math.Ceiling(22 * share), 2, Pen.Bad * (ink.A / 255f));
            }
            else if (!isKey) pen.Centred(words, x, y, ink, Pen.Small);
            else
            {
                // One key above another where two things can be done in the same place.
                while (true)
                {
                    var taken = false;
                    foreach (var key in keys) if (Math.Abs(key.X - x) < 13 && Math.Abs(key.Y - y) < 15) { taken = true; break; }
                    if (!taken) break;
                    y -= 15;
                }
                keys.Add(new Point(x, y));
                pen.Key(words, x - 6, y - 1);
            }
        }
        pen.Batch.End();
    }
}

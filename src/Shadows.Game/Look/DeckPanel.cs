using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What they want done with their cards just now: one held up or thrown away, by its place in the deck, or a sealed one put in with the rest or laid down.</summary>
internal readonly record struct CardChoice(int? Hold = null, int? Discard = null, Item? Unseal = null, Item? LayDown = null);

/// <summary>
/// Your cards, out and spread in front of you. The one in the middle is the one you would hold up. After your own come any
/// sealed ones that you carry, which are nobody's until somebody puts them in a deck.
/// </summary>
internal sealed class DeckPanel(Pen pen, Sheet sheet, Cards cards) : IPanel
{
    /// <summary>One of those laid out, and the thing it is if it is sealed.</summary>
    private readonly record struct Shown(Card Card, Item? Sealed, string Maker);

    private const int Down = 150;
    /// <summary>The share of the way still to go that a card is on every tick.</summary>
    private const double Ease = 0.2;

    private Func<Card, string>? _nameOf;
    private SealedBook _sealed = new();
    private int _front;
    private double _at, _out;
    /// <summary>The one that is about to be thrown away, if it is said twice.</summary>
    private int? _parting;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => (IsOpen, _out, _parting) = (true, 0, null);

    public void Close() => IsOpen = false;

    /// <summary>Brings a card to the front.</summary>
    public void Show(int which) => (_front, _at) = (which, which);

    /// <summary>Takes in what to call each card, and what is on the sealed ones.</summary>
    public void Know(Func<Card, string> nameOf, SealedBook sealedOnes) => (_nameOf, _sealed) = (nameOf, sealedOnes);

    private Shown[] All(Journey journey) =>
        [.. journey.Deck.All.Select(c => new Shown(c, null, "")), .. journey.Pack.Counts.Keys.Where(i => _sealed[i] is not null).OrderBy(i => i.AsSealed).Select(i => new Shown(_sealed[i]!.Card, i, _sealed[i]!.Maker))];

    public CardChoice Step(Input input, Glass glass, Journey journey)
    {
        var all = All(journey);
        var last = all.Length - 1;
        _front = Math.Min(_front, last);
        // The nearest to the middle is over the rest.
        var under = Enumerable.Range(0, last + 1).OrderBy(n => Math.Abs(n - _at)).Cast<int?>().FirstOrDefault(n => IsOver(glass, n!.Value, glass.PixelAt(input.Mouse)));
        var way = (input.Tapped(Keys.E) || input.Tapped(Keys.Right) || input.Wheel < 0 ? 1 : 0) - (input.Tapped(Keys.Q) || input.Tapped(Keys.Left) || input.Wheel > 0 ? 1 : 0);
        var (held, wasFront) = ((int?)null, _front);
        if (way != 0) _front = Math.Clamp(_front + way, 0, last);
        else if (input.LeftClicked && under is { } clicked)
        {
            if (clicked == _front) held = clicked;
            _front = clicked;
        }
        else if (input.Tapped(Keys.Enter)) held = _front;
        _at += (_front - _at) * Ease;
        _out += (1 - _out) * Ease;
        if (_front != wasFront) _parting = null;

        if (held is { } chosen) return all[chosen].Sealed is { } thing ? new(Unseal: thing) : new(chosen);
        if (_front == 0 || !(input.Tapped(Keys.Delete) || (input.RightClicked && under == _front))) return default;
        if (all[_front].Sealed is { } down) return new(LayDown: down);
        if (_parting is null)
        {
            _parting = _front;
            return default;
        }
        _parting = null;
        return new(Discard: _front);
    }

    public void Draw(Journey journey, Glass glass, in Palette p)
    {
        if (_nameOf is not { } nameOf) return;
        var (all, middle) = (All(journey), glass.Size.X / 2);
        cards.Smoothly(() =>
        {
            foreach (var n in Enumerable.Range(0, all.Length).OrderByDescending(n => Math.Abs(n - _at)))
            {
                var (where, scale, tilt) = PlaceOf(glass, n);
                var ink = Color.Lerp(Color.White, new Color(118, 114, 134), (float)Math.Min(1, Math.Abs(n - _at)) * 0.7f);
                cards.Draw(all[n].Card, where, scale, tilt, ink);
                if (all[n].Sealed is null) continue;
                // A blob of wax in the corner, for as long as nobody has put it with their own.
                var wax = where + Vector2.Transform(new Vector2(Cards.Wide / 2f - 13, 13 - Cards.Tall / 2f) * scale, Matrix.CreateRotationZ(tilt));
                foreach (var (wide, shade) in new[] { (24f, 0.72f), (19f, 1f), (9f, 0.8f) })
                    pen.Batch.Draw(sheet.Texture, wax, Sheet.Disc, Blocks.Dim(Icons.Wax, shade * ink.R / 255f), 0, new Vector2(12), wide * scale / 24, SpriteEffects.None, 0);
            }
        });
        var front = all[Math.Min(_front, all.Length - 1)];
        if (Math.Abs(_front - _at) < 0.04)
        {
            var isGoing = _parting == _front;
            cards.Write(isGoing ? "Again: throw it away" : nameOf(front.Card), front.Sealed is null ? Words.Whereabouts(front.Card.Dimension) : $"sealed, from {front.Maker}", PlaceOf(glass, _front).Where, isGoing);
        }
        var under = Down + Cards.Tall / 2 + 8;
        var isSealed = front.Sealed is not null;
        List<(string, string)> ways = [("Q E", "flip")];
        if (!isSealed) ways.Add(("Enter", "hold it up"));
        else if (!journey.Deck.IsFull) ways.Add(("Enter", "put it in your deck"));
        if (!journey.Deck.IsFull) ways.Add(("N", "make a card"));
        if (_front != 0) ways.Add(("Del", isSealed ? "lay it down" : "throw it away"));
        var count = $"{journey.Deck.All.Count}/{Deck.Most}";
        var wide = ways.Sum(w => pen.HintWidth(w.Item1, w.Item2) + 14) + 10 + pen.Width(count) + 8;
        pen.Board(new Rectangle(middle - wide / 2, under, wide, 26));
        pen.Hints(ways, middle - (pen.Width(count) + 8) / 2, under + 6, Pen.Ink);
        pen.Text(count, middle + wide / 2 - pen.Width(count) - 10, under + 5, Pen.Quiet);
    }

    /// <summary>Where a card is in the fan. The further from the front, the smaller it is and the more it leans, and the closer they lie together.</summary>
    private (Vector2 Where, float Scale, float Tilt) PlaceOf(Glass glass, int n)
    {
        var (off, side) = (Math.Abs(n - _at), Math.Sign(n - _at));
        var rise = (1 - _out) * 170;
        var where = new Vector2((float)(glass.Size.X / 2 + side * (1 - Math.Exp(-off * 0.55)) * 236 * _out), (float)(Down + (1 - Math.Exp(-off * 0.3)) * 44 + rise));
        if (off < 0.04) where = new Vector2(glass.Size.X / 2, (int)where.Y);
        return (where, (float)(0.56 + 0.44 * Math.Exp(-off * 1.1)), (float)(side * 0.42 * (1 - Math.Exp(-off * 0.4)) * _out));
    }

    private bool IsOver(Glass glass, int n, Point at)
    {
        var (where, scale, tilt) = PlaceOf(glass, n);
        var off = Vector2.Transform(at.ToVector2() - where, Matrix.CreateRotationZ(-tilt)) / scale;
        return Math.Abs(off.X) <= Cards.Wide / 2f && Math.Abs(off.Y) <= Cards.Tall / 2f;
    }
}

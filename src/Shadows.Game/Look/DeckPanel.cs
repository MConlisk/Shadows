using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Your cards, out and spread in front of you. The one in the middle is the one you would hold up.</summary>
internal sealed class DeckPanel(Pen pen, Cards cards) : IPanel
{
    private const int Down = 150;
    /// <summary>The share of the way still to go that a card is on every tick.</summary>
    private const double Ease = 0.2;

    private Town? _town;
    private Func<Card, bool> _isTheirs = _ => false;
    private int _front;
    private double _at, _out;
    /// <summary>The one that is about to be thrown away, if it is said twice.</summary>
    private int? _parting;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => (IsOpen, _out, _parting) = (true, 0, null);

    public void Close() => IsOpen = false;

    /// <summary>Brings a card to the front.</summary>
    public void Show(int which) => (_front, _at) = (which, which);

    /// <summary>Takes in where the town is, and whose land is whose.</summary>
    public void Know(Town town, Func<Card, bool> isTheirs) => (_town, _isTheirs) = (town, isTheirs);

    /// <summary>What they want done just now: a card held up, or one thrown away.</summary>
    public (int? Hold, int? Discard) Step(Input input, View view, Journey journey)
    {
        var last = journey.Deck.All.Count - 1;
        _front = Math.Min(_front, last);
        // The nearest to the middle is over the rest.
        var under = Enumerable.Range(0, last + 1).OrderBy(n => Math.Abs(n - _at)).Cast<int?>().FirstOrDefault(n => IsOver(view, n!.Value, view.PixelAt(input.Mouse)));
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

        if (_front == 0 || !(input.Tapped(Keys.Delete) || (input.RightClicked && under == _front))) return (held, null);
        if (_parting is null)
        {
            _parting = _front;
            return default;
        }
        _parting = null;
        return (null, _front);
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        if (_town is not { } town) return;
        var (all, middle) = (journey.Deck.All, view.Size.X / 2);
        cards.Smoothly(() =>
        {
            foreach (var n in Enumerable.Range(0, all.Count).OrderByDescending(n => Math.Abs(n - _at)))
            {
                var (where, scale, tilt) = PlaceOf(view, n);
                cards.Draw(all[n], where, scale, tilt, Color.Lerp(Color.White, new Color(118, 114, 134), (float)Math.Min(1, Math.Abs(n - _at)) * 0.7f));
            }
        });
        if (_front < all.Count && Math.Abs(_front - _at) < 0.04)
        {
            var (card, isGoing) = (all[_front], _parting == _front);
            cards.Write(isGoing ? "Again: throw it away" : Words.Of(card, town, _isTheirs(card)), Words.Whereabouts(card.Dimension), PlaceOf(view, _front).Where, isGoing);
        }
        var under = Down + Cards.Tall / 2 + 8;
        const string how = "Q E  flip through them      Enter or click  hold it up";
        var also = $"{all.Count} of {Deck.Most}      {(journey.Deck.IsFull ? "no room for more" : "N  make one of this place")}{(_front == 0 ? "" : "      Delete  throw it away")}";
        var wide = Math.Max(pen.Width(how), pen.Width(also)) + 24;
        pen.Box(middle - wide / 2, under, wide, 34, Pen.Panel * 0.84f);
        pen.Centred(how, middle, under + 1, Pen.Ink);
        pen.Centred(also, middle, under + 17, Pen.Quiet);
    }

    /// <summary>Where a card is in the fan. The further from the front, the smaller it is and the more it leans, and the closer they lie together.</summary>
    private (Vector2 Where, float Scale, float Tilt) PlaceOf(View view, int n)
    {
        var (off, side) = (Math.Abs(n - _at), Math.Sign(n - _at));
        var rise = (1 - _out) * 170;
        var where = new Vector2((float)(view.Size.X / 2 + side * (1 - Math.Exp(-off * 0.55)) * 236 * _out), (float)(Down + (1 - Math.Exp(-off * 0.3)) * 44 + rise));
        if (off < 0.04) where = new Vector2(view.Size.X / 2, (int)where.Y);
        return (where, (float)(0.56 + 0.44 * Math.Exp(-off * 1.1)), (float)(side * 0.42 * (1 - Math.Exp(-off * 0.4)) * _out));
    }

    private bool IsOver(View view, int n, Point at)
    {
        var (where, scale, tilt) = PlaceOf(view, n);
        var off = Vector2.Transform(at.ToVector2() - where, Matrix.CreateRotationZ(-tilt)) / scale;
        return Math.Abs(off.X) <= Cards.Wide / 2f && Math.Abs(off.Y) <= Cards.Tall / 2f;
    }
}

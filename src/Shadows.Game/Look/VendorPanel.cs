using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What a vendor has with them, and what they would take for it. With a cryptographer, it is your own cards that are laid out.</summary>
internal sealed class VendorPanel(SpriteBatch batch, Sheet sheet, Pen pen, Cards cards) : IPanel
{
    private const int Wide = 476, Edge = 12, Line = 15, RowTall = 26, Top = 60, TableTall = 128;
    /// <summary>How big a card is on the table, and how far apart they lie.</summary>
    private const float Small = 0.5f;
    private const int Between = 92;
    private const double Ease = 0.2;

    private Sighting? _who;
    private Stall? _stall;
    private Func<Card, string> _nameOf = _ => "";
    private bool _isPassing;
    private int _front;
    private double _at;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => (IsOpen, _front, _at) = (true, 0, 0);

    public void Close() => (IsOpen, _stall) = (false, null);

    /// <summary>Takes in who they are talking to, and what those have to say once they have said it.</summary>
    /// <param name="isPassing">Only passing through the town.</param>
    public void Know(Sighting who, Stall? stall, bool isPassing, Func<Card, string> nameOf) => (_who, _stall, _isPassing, _nameOf) = (who, stall, isPassing, nameOf);

    /// <summary>What they would like just now: one of the deals, or a card sealed, by its place in the deck.</summary>
    public (int? Deal, int? Seal) Step(Input input, View view, Journey journey)
    {
        if (_stall is not { } stall) return default;
        var mouse = view.PixelAt(input.Mouse);
        if (!stall.Seals)
        {
            for (var n = 0; n < stall.Deals.Count; n++)
                if ((input.Tapped(Keys.D1 + n) || (input.LeftClicked && DealPlace(view, n).Contains(mouse))) && Can(journey, stall, n)) return (n, null);
            return default;
        }
        // Everybody has the town's already, so there is nothing to be had for that.
        var last = journey.Deck.Taken.Count - 1;
        if (last < 0) return default;
        _front = Math.Clamp(_front, 0, last);
        _at += (_front - _at) * Ease;
        var way = (input.Tapped(Keys.E) || input.Tapped(Keys.Right) || input.Wheel < 0 ? 1 : 0) - (input.Tapped(Keys.Q) || input.Tapped(Keys.Left) || input.Wheel > 0 ? 1 : 0);
        _front = Math.Clamp(_front + way, 0, last);
        var isPressed = input.Tapped(Keys.Enter);
        if (input.LeftClicked && Enumerable.Range(0, last + 1).Where(n => CardPlace(view, n).Contains(mouse)).Cast<int?>().FirstOrDefault() is { } clicked) (isPressed, _front) = (clicked == _front, clicked);
        return isPressed && journey.Has(stall.Fee.What) >= stall.Fee.Count ? (null, _front + 1) : default;
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        if (_who is not { Vendor: { } kind } who) return;
        var left = Left(view);
        var words = _stall is null ? [] : pen.Wrap(Words.Greeting(_stall, _isPassing), Wide - 2 * Edge).Take(Said).ToArray();
        var tall = Head + (_stall is not { } s ? 0 : s.Seals ? TableTall : s.Deals.Count * RowTall) + 24;
        pen.Box(left, Top, Wide, tall, Pen.Panel * 0.9f);
        pen.Box(left, Top, Wide, 1, Scene.VendorColour(kind));
        pen.Text(who.Name, left + Edge, Top + 6, Pen.Lit);
        pen.Text(Words.Of(kind), left + Edge + 8 + pen.Width(who.Name), Top + 6, Pen.Quiet);
        for (var n = 0; n < words.Length; n++) pen.Text(words[n], left + Edge, Top + 26 + n * Line, Pen.Ink);
        if (_stall is not { } stall) return;

        if (stall.Seals) DrawTable(journey, view, stall, p);
        else for (var n = 0; n < stall.Deals.Count; n++) DrawDeal(journey, view, stall, n, p);
        pen.Text("V  goodbye", left + Edge, Top + tall - 18, Pen.Quiet);
    }

    private void DrawDeal(Journey journey, View view, Stall stall, int n, in Palette p)
    {
        var (place, (deal, left), can) = (DealPlace(view, n), stall.Deals[n], Can(journey, stall, n));
        var (ink, fade) = (can ? Pen.Ink : Pen.Quiet * 0.8f, can ? 1 : 0.45f);
        if (can) pen.Box(place.X, place.Y, place.Width, place.Height - 2, Pen.Lit * 0.07f);
        pen.Text($"{n + 1}", place.X + 6, place.Y + 4, can ? Pen.Lit : Pen.Quiet);
        Icons.Draw(batch, sheet, deal.Gives, place.X + 22, place.Y + 4, p, fade);
        pen.Text(Words.Some(deal.Gives, deal.Count), place.X + 44, place.Y + 4, ink);
        pen.Text("for", place.X + 176, place.Y + 4, Pen.Quiet);
        Icons.Draw(batch, sheet, deal.Takes, place.X + 200, place.Y + 4, p, fade);
        pen.Text(Words.Some(deal.Takes, deal.Price), place.X + 222, place.Y + 4, ink);
        var note = left == 0 ? "all gone" : $"you have {journey.Has(deal.Takes)}";
        pen.Text(note, place.Right - 6 - pen.Width(note), place.Y + 4, left > 0 && journey.Has(deal.Takes) >= deal.Price ? Pen.Good : Pen.Quiet);
    }

    private void DrawTable(Journey journey, View view, Stall stall, in Palette p)
    {
        var (middle, y, taken) = (view.Size.X / 2, Top + Head, journey.Deck.Taken);
        if (taken.Count == 0)
        {
            pen.Centred("You have no card to show but the one of the town, and everybody has that.", middle, y + 24, Pen.Ink);
            pen.Centred("N makes a card of wherever you are.", middle, y + 24 + Line, Pen.Quiet);
            return;
        }
        cards.Smoothly(() =>
        {
            foreach (var n in Enumerable.Range(0, taken.Count).OrderByDescending(n => Math.Abs(n - _at)))
            {
                var (place, off) = (CardPlace(view, n), (float)Math.Abs(n - _at));
                if (off < 3) cards.Draw(taken[n], place.Center.ToVector2(), Small, 0, Color.White * MathHelper.Lerp(1, 0.35f, Math.Min(1, off)) * Math.Clamp(3 - off, 0, 1));
            }
        });
        var has = journey.Has(stall.Fee.What);
        pen.Centred(_nameOf(taken[Math.Clamp(_front, 0, taken.Count - 1)]), middle, y + 74, Pen.Lit);
        var (cost, own) = ($"Enter or click  seal a copy, for {Words.Some(stall.Fee.What, stall.Fee.Count)}", $"you have {has}");
        var x = middle - (22 + pen.Width(cost) + 10 + pen.Width(own)) / 2;
        Icons.Draw(batch, sheet, stall.Fee.What, x, y + 93, p, has >= stall.Fee.Count ? 1 : 0.45f);
        pen.Text(cost, x + 22, y + 93, has >= stall.Fee.Count ? Pen.Ink : Pen.Quiet);
        pen.Text(own, x + 32 + pen.Width(cost), y + 93, has >= stall.Fee.Count ? Pen.Good : Pen.Bad);
        if (taken.Count > 1) pen.Centred("Q E  another", middle, y + 109, Pen.Quiet);
    }

    /// <summary>They have some left, and whoever asks has the price.</summary>
    private static bool Can(Journey journey, Stall stall, int n) => stall.Deals[n] is var (deal, left) && left > 0 && journey.Has(deal.Takes) >= deal.Price;

    private const int Said = 3, Head = 26 + Said * Line + 6;

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle DealPlace(View view, int n) => new(Left(view) + Edge - 4, Top + Head + n * RowTall, Wide - 2 * Edge + 8, RowTall);

    private Rectangle CardPlace(View view, int n)
    {
        var (wide, tall) = ((int)(Cards.Wide * Small), (int)(Cards.Tall * Small));
        return new Rectangle((int)(view.Size.X / 2 + (n - _at) * Between - wide / 2.0), Top + Head, wide, tall);
    }
}

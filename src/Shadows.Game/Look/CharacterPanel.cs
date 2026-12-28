using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What was decided just now: what to be, or what to get better at.</summary>
internal readonly record struct Decision(CharacterClass? Be, AttributeKind? Raise);

/// <summary>What you are, and what each attribute does for you. Until you have said what you are, there are the classes to choose from.</summary>
internal sealed class CharacterPanel(Pen pen) : IPanel
{
    private const int Wide = 476, Edge = 12, Line = 15, Top = 66, ClassTall = 30, AttributeTall = 18;

    /// <summary>Chosen, and waiting to be sure of. It can't be changed afterwards.</summary>
    private CharacterClass _leaning;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => (IsOpen, _leaning) = (true, CharacterClass.None);

    public void Close() => IsOpen = false;

    public Decision Step(Input input, View view, Journey journey)
    {
        var you = journey.Character;
        var mouse = view.PixelAt(input.Mouse);
        if (you.Class != CharacterClass.None)
        {
            var kind = Asked(Character.Attributes, n => AttributePlace(view, you, n));
            return kind is { } k && you.CanRaise(k) ? new Decision(null, k) : default;
        }
        if (Grid.Arrows(input).Down is not 0 and var way)
        {
            var at = Character.Classes.ToList().IndexOf(_leaning);
            _leaning = Character.Classes[at < 0 ? 0 : Math.Clamp(at + way, 0, Character.Classes.Count - 1)];
        }
        var pointed = Asked(Character.Classes, n => ClassPlace(view, n));
        var isSure = _leaning != CharacterClass.None && (input.Tapped(Keys.Enter) || pointed == _leaning);
        if (isSure) return new Decision(_leaning, null);
        _leaning = pointed ?? _leaning;
        return default;

        T? Asked<T>(IReadOnlyList<T> all, Func<int, Rectangle> placeOf) where T : struct
        {
            for (var n = 0; n < all.Count; n++) if (input.Tapped(Keys.D1 + n) || (input.LeftClicked && placeOf(n).Contains(mouse))) return all[n];
            return null;
        }
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var you = journey.Character;
        var left = Left(view);
        var foot = AttributePlace(view, you, Character.Attributes.Count).Y + 4;
        pen.Box(left, Top, Wide, foot + (you.Class == CharacterClass.None ? 1 : 2) * Line + 6 - Top, Pen.Panel * 0.92f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Text(journey.Name, left + Edge, Top + 5, Pen.Lit);
        pen.Text(Words.Standing(you), left + Edge + pen.Width(journey.Name) + 10, Top + 5, Pen.Ink);
        var toCome = Words.ToCome(you);
        pen.Text(toCome, left + Wide - Edge - pen.Width(toCome), Top + 5, Pen.Quiet);

        if (you.Class == CharacterClass.None)
            for (var n = 0; n < Character.Classes.Count; n++)
            {
                var (who, place) = (Character.Classes[n], ClassPlace(view, n));
                if (who == _leaning) pen.Box(place.X, place.Y, place.Width, place.Height, Pen.Lit * 0.16f);
                pen.Text($"{n + 1}  {Words.Of(who)}", place.X + 6, place.Y + 1, who == _leaning ? Pen.Lit : Pen.Ink);
                var start = Words.Start(who);
                pen.Text(start, place.Right - 6 - pen.Width(start), place.Y + 1, Pen.Good);
                pen.Text(Words.Mastery(who), place.X + 24, place.Y + 13, Pen.Quiet);
            }

        for (var n = 0; n < Character.Attributes.Count; n++)
        {
            var (kind, place) = (Character.Attributes[n], AttributePlace(view, you, n));
            var canRaise = you.CanRaise(kind);
            if (canRaise) pen.Box(place.X, place.Y, place.Width, place.Height - 2, Pen.Good * 0.14f);
            pen.Text(canRaise ? $"{n + 1}  {Words.Of(kind)}" : $"   {Words.Of(kind)}", place.X + 6, place.Y, canRaise ? Pen.Good : Pen.Ink);
            var value = $"{you[kind]}";
            pen.Text(value, place.X + 116 - pen.Width(value), place.Y, Pen.Lit);
            pen.Text(Words.Does(you, kind), place.X + 130, place.Y, Pen.Quiet);
        }
        if (you.Class == CharacterClass.None)
        {
            pen.Text(_leaning == CharacterClass.None ? "Choose with 1 to 4 or the mouse. You choose only once." : $"Press Enter, or click again, to be a {Words.Of(_leaning)} for good.", left + Edge, foot, Pen.Lit);
            return;
        }
        if (you.Unspent > 0) pen.Text($"{Words.Count(you.Unspent, "point")} to spend. Press a number, or click.", left + Edge, foot, Pen.Good);
        pen.Text("Beasts and jobs teach you. Each level brings points to spend.", left + Edge, foot + Line, Pen.Quiet);
    }

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle ClassPlace(View view, int n) => new(Left(view) + Edge - 6, Top + 26 + n * ClassTall, Wide - 2 * Edge + 12, ClassTall - 2);

    private static Rectangle AttributePlace(View view, Character you, int n) =>
        new(Left(view) + Edge - 6, Top + 28 + (you.Class == CharacterClass.None ? Character.Classes.Count * ClassTall + 4 : 0) + n * AttributeTall, Wide - 2 * Edge + 12, AttributeTall);
}

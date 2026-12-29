using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What was decided just now: to get better at something, or to go and change how they look.</summary>
internal readonly record struct Decision(AttributeKind? Raise, bool Dress);

/// <summary>What you are, and what each attribute does for you.</summary>
internal sealed class CharacterPanel(SpriteBatch batch, Sheet sheet, Art art, Pen pen, People people) : IPanel
{
    private const int Wide = 500, Edge = 12, Line = 15, Top = 66, AttributeTall = 33, Zoom = 2, PortraitWide = 88, PortraitTall = 4 * AttributeTall - 3;

    private readonly Vista _vista = new(batch, sheet, art);

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => IsOpen = true;

    public void Close() => IsOpen = false;

    public Decision Step(Input input, Glass glass, Journey journey)
    {
        var (you, mouse) = (journey.Character, glass.PixelAt(input.Mouse));
        if (input.Tapped(Keys.L) || (input.LeftClicked && Portrait(glass).Contains(mouse))) return new Decision(null, true);
        for (var n = 0; n < Character.Attributes.Count; n++)
            if ((input.Tapped(Keys.D1 + n) || (input.LeftClicked && AttributePlace(glass, n).Contains(mouse))) && you.CanRaise(Character.Attributes[n])) return new Decision(Character.Attributes[n], false);
        return default;
    }

    public void Draw(Journey journey, Glass glass, in Palette p)
    {
        var you = journey.Character;
        var (left, foot) = (Left(glass), AttributePlace(glass, Character.Attributes.Count).Y + 4);
        pen.Board(new Rectangle(left, Top, Wide, foot + 22 - Top));
        pen.Text(journey.Name, left + Edge, Top + 5, Pen.Lit);
        pen.Text(Words.Standing(you), left + Edge + pen.Width(journey.Name) + 10, Top + 5, Pen.Ink);
        var toCome = Words.ToCome(you);
        pen.Text(toCome, left + Wide - Edge - pen.Width(toCome), Top + 5, Pen.Quiet);

        // As they are, with all they have on.
        var (place, outfit) = (Portrait(glass), Outfit.Of(journey));
        _vista.Draw(place, place.Bottom - 16, 1, p);
        people.Draw(new Guise(you.Looks, outfit, HasLantern: true), Act.Stand, 0, new Vector2(place.Center.X, place.Bottom - 15), 1, Color.White, Zoom);

        for (var n = 0; n < Character.Attributes.Count; n++)
        {
            var (kind, row) = (Character.Attributes[n], AttributePlace(glass, n));
            var canRaise = you.CanRaise(kind);
            if (canRaise) pen.Box(row.X, row.Y, row.Width, row.Height - 3, Pen.Good * 0.14f);
            if (canRaise) pen.Key($"{n + 1}", row.X + 84, row.Y + 1);
            pen.Text(Words.Of(kind), row.X + 6, row.Y, canRaise ? Pen.Good : Pen.Ink);
            Creator.DrawPips(pen, row.X + 104, row.Y + 4, you[kind]);
            pen.Text($"{you[kind]}", row.X + 202, row.Y, Pen.Lit);
            pen.Text(Words.Does(you, kind), row.X + 6, row.Y + 14, Pen.Quiet);
        }
        if (you.Unspent > 0) pen.Text($"{Words.Count(you.Unspent, "point")} to spend", left + Edge + PortraitWide + 14, foot, Pen.Good);
        pen.Hint("L", "looks", left + Edge, foot + 1, Pen.Ink);
    }

    private static int Left(Glass glass) => (glass.Size.X - Wide) / 2;

    private static Rectangle Portrait(Glass glass) => new(Left(glass) + Edge, Top + 28, PortraitWide, PortraitTall);

    private static Rectangle AttributePlace(Glass glass, int n) => new(Left(glass) + Edge + PortraitWide + 8, Top + 28 + n * AttributeTall, Wide - 2 * Edge - PortraitWide - 8, AttributeTall);
}

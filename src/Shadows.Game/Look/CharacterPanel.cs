using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What was decided just now: to get better at something, or to go and change how they look.</summary>
internal readonly record struct Decision(AttributeKind? Raise, bool Dress);

/// <summary>What you are, and what each attribute does for you.</summary>
internal sealed class CharacterPanel(SpriteBatch batch, Sheet sheet, Pen pen, People people) : IPanel
{
    private const int Wide = 500, Edge = 12, Line = 15, Top = 66, AttributeTall = 33, Zoom = 5, PortraitWide = 88, PortraitTall = 4 * AttributeTall - 3;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => IsOpen = true;

    public void Close() => IsOpen = false;

    public Decision Step(Input input, View view, Journey journey)
    {
        var (you, mouse) = (journey.Character, view.PixelAt(input.Mouse));
        if (input.Tapped(Keys.L) || (input.LeftClicked && Portrait(view).Contains(mouse))) return new Decision(null, true);
        for (var n = 0; n < Character.Attributes.Count; n++)
            if ((input.Tapped(Keys.D1 + n) || (input.LeftClicked && AttributePlace(view, n).Contains(mouse))) && you.CanRaise(Character.Attributes[n])) return new Decision(Character.Attributes[n], false);
        return default;
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var you = journey.Character;
        var (left, foot) = (Left(view), AttributePlace(view, Character.Attributes.Count).Y + 4);
        pen.Box(left, Top, Wide, foot + 2 * Line + 6 - Top, Pen.Panel * 0.92f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Text(journey.Name, left + Edge, Top + 5, Pen.Lit);
        pen.Text(Words.Standing(you), left + Edge + pen.Width(journey.Name) + 10, Top + 5, Pen.Ink);
        var toCome = Words.ToCome(you);
        pen.Text(toCome, left + Wide - Edge - pen.Width(toCome), Top + 5, Pen.Quiet);

        // As they are, with all they have on.
        var (place, outfit) = (Portrait(view), Outfit.Of(journey));
        pen.Box(place.X, place.Y, place.Width, place.Height, p.SkyTop);
        batch.Draw(sheet.Texture, new Rectangle(place.X, place.Y, place.Width, place.Height - 6), Sheet.Fade, p.SkyLow);
        pen.Box(place.X, place.Bottom - 6, place.Width, 6, p.Earth);
        pen.Box(place.X, place.Bottom - 6, place.Width, 2, p.Grass);
        var where = new Vector2(place.Center.X - Figure.Wide * Zoom / 2, place.Bottom - 6 - Figure.Tall * Zoom);
        people.DrawShouldered(outfit.Held, where, 1, 1, Zoom);
        people.Draw(you.Looks, outfit, 0, where, 1, Color.White, Zoom);

        for (var n = 0; n < Character.Attributes.Count; n++)
        {
            var (kind, row) = (Character.Attributes[n], AttributePlace(view, n));
            var canRaise = you.CanRaise(kind);
            if (canRaise) pen.Box(row.X, row.Y, row.Width, row.Height - 3, Pen.Good * 0.14f);
            pen.Text(canRaise ? $"{n + 1}  {Words.Of(kind)}" : Words.Of(kind), row.X + 6, row.Y, canRaise ? Pen.Good : Pen.Ink);
            Creator.DrawPips(pen, row.X + 104, row.Y + 4, you[kind]);
            pen.Text($"{you[kind]}", row.X + 202, row.Y, Pen.Lit);
            pen.Text(Words.Does(you, kind), row.X + 6, row.Y + 14, Pen.Quiet);
        }
        pen.Text(you.Unspent > 0 ? $"{Words.Count(you.Unspent, "point")} to spend. Press a number, or click." : "Beasts and jobs teach you. Each level brings points to spend.", left + Edge, foot, you.Unspent > 0 ? Pen.Good : Pen.Quiet);
        pen.Text("L  change how you look", left + Edge, foot + Line, Pen.Ink);
    }

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle Portrait(View view) => new(Left(view) + Edge, Top + 28, PortraitWide, PortraitTall);

    private static Rectangle AttributePlace(View view, int n) => new(Left(view) + Edge + PortraitWide + 8, Top + 28 + n * AttributeTall, Wide - 2 * Edge - PortraitWide - 8, AttributeTall);
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What somebody settled on: how they look, and if it wasn't settled already, what they are.</summary>
internal readonly record struct Creation(CharacterClass? Be, Looks Looks);

/// <summary>
/// Where you decide who you are, over the whole screen. Someone new chooses what to be and then how they look. After that
/// only looks can be changed, as often as they like.
/// </summary>
internal sealed class Creator(SpriteBatch batch, Sheet sheet, Pen pen, People people) : IPanel
{
    private const int Wide = 620, Tall = 340, Zoom = 8, PortraitWide = 24 * Zoom, PortraitTall = 262, Ground = 6 * Zoom;
    private const int Beside = PortraitWide + 16, Below = 32, Label = 84, CardWide = 100, CardTall = 158, CardZoom = 4;
    /// <summary>The parts of a figure that hair and hats show on, and that clothes do.</summary>
    private static readonly Rectangle HeadPart = new(0, 0, Figure.Wide, 14), BodyPart = new(0, 9, Figure.Wide, 14);
    private static readonly Color Dull = new(60, 62, 82), Inside = new(18, 18, 30);

    private readonly Random _random = new();
    private Looks _looks;
    private CharacterClass _leaning;
    private Feature _feature;
    private bool _isNew, _onLooks;
    private int _facing = 1;
    private double _time;
    private Point _mouse;

    public bool IsOpen { get; private set; }
    public bool IsWhole => true;

    public void Open(Journey journey) => Open(journey, null);

    /// <param name="usual">How they look in other worlds, to begin with, if they have been to any.</param>
    public void Open(Journey journey, Looks? usual)
    {
        var you = journey.Character;
        (IsOpen, _isNew, _leaning) = (true, you.Class == CharacterClass.None, CharacterClass.None);
        // Someone who hasn't said wears a hood, and there would be no seeing what is under it.
        _looks = usual ?? (_isNew ? you.Looks.With(Feature.Headwear, (int)Headwear.None) : you.Looks);
        (_onLooks, _feature, _facing) = (!_isNew, Feature.Skin, 1);
    }

    public void Close() => IsOpen = false;

    /// <summary>One tick. Returns what they settled on, once they have.</summary>
    public Creation? Step(Input input, View view)
    {
        _time += Journey.Tick;
        var mouse = _mouse = view.PixelAt(input.Mouse);
        bool Clicked(Rectangle place) => input.LeftClicked && place.Contains(mouse);

        if (Clicked(Portrait(view))) _facing = -_facing;
        if (input.Tapped(Keys.R) || Clicked(DicePlace(view))) _looks = Looks.Any(_random);
        if (Clicked(LaterPlace(view))) Close();
        if (_isNew)
        {
            if (input.Tapped(Keys.Tab)) _onLooks = !_onLooks;
            for (var n = 0; n < 2; n++) if (Clicked(TabPlace(view, n))) _onLooks = n == 1;
        }
        if (_onLooks) StepLooks(input, view, mouse);
        else StepClass(input, view, mouse);

        if (!input.Tapped(Keys.Enter) && !Clicked(NextPlace(view))) return null;
        if (_isNew && !_onLooks) _onLooks = _leaning != CharacterClass.None;
        else if (_isNew && _leaning == CharacterClass.None) _onLooks = false;
        else return new Creation(_isNew ? _leaning : null, _looks);
        return null;
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        pen.Box(0, 0, view.Size.X, view.Size.Y, Pen.Panel * 0.9f);
        var (left, top) = (Left(view), Top(view));
        var big = pen.Width(journey.Name, 2 * Pen.Plain) <= PortraitWide;
        pen.Text(journey.Name, left, top + (big ? -4 : 6), Pen.Lit, big ? 2 * Pen.Plain : Pen.Plain);
        DrawPortrait(journey, view, p);
        if (_isNew)
            for (var n = 0; n < 2; n++)
            {
                var (place, isHere) = (TabPlace(view, n), _onLooks == (n == 1));
                pen.Box(place.X, place.Y, place.Width, place.Height, isHere ? Pen.Lit * 0.2f : Inside);
                pen.Box(place.X, place.Bottom - 1, place.Width, 1, isHere ? Pen.Lit : Dull);
                pen.Centred(n == 0 ? "what you are" : "how you look", place.Center.X, place.Y + 2, isHere ? Pen.Lit : Pen.Quiet);
            }
        else pen.Text("how you look", left + Beside, top + 6, Pen.Lit);

        if (_onLooks) DrawLooks(view);
        else DrawClasses(view, p);

        DrawButton(DicePlace(view), "R  surprise me", Pen.Ink);
        DrawButton(LaterPlace(view), _isNew ? "Esc  later" : "Esc  back", Pen.Quiet);
        var isSettled = !_isNew || _leaning != CharacterClass.None;
        DrawButton(NextPlace(view), !isSettled ? "choose one of the four" : !_onLooks ? $"Enter  a {Words.Of(_leaning)}, looking like..." : _isNew ? $"Enter  begin as a {Words.Of(_leaning)}" : "Enter  done", isSettled ? Pen.Good : Pen.Quiet);
    }

    private void StepClass(Input input, View view, Point mouse)
    {
        var all = Character.Classes;
        var at = (int)_leaning - 1;
        if (Grid.Arrows(input).Across is not 0 and var way) _leaning = all[at < 0 ? 0 : (at + way + all.Count) % all.Count];
        for (var n = 0; n < all.Count; n++) if (input.Tapped(Keys.D1 + n) || (input.LeftClicked && CardPlace(view, n).Contains(mouse))) _leaning = all[n];
    }

    private void StepLooks(Input input, View view, Point mouse)
    {
        var (across, down) = Grid.Arrows(input);
        _feature = (Feature)(((int)_feature + down + Looks.Features.Count) % Looks.Features.Count);
        var many = Looks.Choices(_feature);
        if (across != 0) _looks = _looks.With(_feature, (_looks[_feature] + across + many) % many);
        if (!input.LeftClicked) return;
        foreach (var feature in Looks.Features)
            for (var n = 0; n < Looks.Choices(feature); n++)
                if (ChoicePlace(view, feature, n).Contains(mouse)) (_feature, _looks) = (feature, _looks.With(feature, n));
    }

    /// <summary>You, eight times as large, somewhere like where you are standing.</summary>
    private void DrawPortrait(Journey journey, View view, in Palette p)
    {
        var place = Portrait(view);
        var ground = place.Bottom - Ground;
        DrawBackdrop(place, ground, p);
        batch.Draw(sheet.Texture, new Rectangle(place.X + 24, place.Y + 18, 36, 36), Sheet.Disc, new Color(255, 244, 214) * (0.85f - 0.6f * p.HazeDepth));
        var kind = Country.Of(journey.ColumnAt(journey.Body.Column).Ground.Biome).Tree ?? Land.TreesOf(journey.Here);
        for (var n = 1; n <= 4; n++) batch.Draw(sheet.Texture, new Rectangle(place.X + 24, ground - 16 * n, 16, 16), Sheet.Trunk((byte)kind, (uint)n), kind == Trees.Cactus ? Palette.Cactus : Color.White);
        DrawWithin(place, new Rectangle(place.X + 32 - Sheet.CrownWide, ground - 132, 2 * Sheet.CrownWide, 2 * Sheet.CrownTall), Sheet.Crown(kind, 1), p.LeafOf(kind));

        // Standing a while, then walking a while, so that both can be seen.
        var frame = _time % 5 < 2 ? 0 : 1 + (int)(_time * 7) % 4;
        var where = new Vector2(place.Center.X - Figure.Wide * Zoom / 2, ground - Figure.Tall * Zoom);
        var lamp = new Point((int)where.X + (_facing > 0 ? 14 : 2) * Zoom, (int)where.Y + 14 * Zoom);
        foreach (var wide in new[] { 116, 76, 44 }) DrawWithin(place, new Rectangle(lamp.X - wide / 2, lamp.Y - wide / 2, wide, wide), Sheet.Disc, new Color(255, 214, 120) * 0.13f);
        people.Draw(_looks, default, frame, where, _facing, Color.White, Zoom);
        for (var n = 0; n < 3; n++) batch.Draw(sheet.Texture, new Rectangle(place.X + n * 8 * Zoom, ground - 8 * Zoom, 8 * Zoom, 8 * Zoom), Sheet.Tuft((uint)n), Color.Lerp(p.Grass, Color.Black, 0.12f));
        var who = _isNew ? _leaning : journey.Character.Class;
        if (who != CharacterClass.None) pen.Centred(_isNew ? $"a {Words.Of(who)}" : Words.Standing(journey.Character), place.Center.X, place.Bottom - 20, Pen.Ink);
        Frame(place, Pen.Lit * 0.6f);
    }

    /// <summary>A bit of land with sky over it.</summary>
    private void DrawBackdrop(Rectangle place, int ground, in Palette p)
    {
        pen.Box(place.X, place.Y, place.Width, place.Height, p.SkyTop);
        batch.Draw(sheet.Texture, new Rectangle(place.X, place.Y, place.Width, ground - place.Y), Sheet.Fade, p.SkyLow);
        var (tall, square) = (place.Bottom - ground, 8 * Zoom);
        for (var x = place.X; x < place.Right; x += square)
        {
            var wide = Math.Min(square, place.Right - x);
            foreach (var (picture, ink) in new[] { (Sheet.Earth((uint)x), p.Earth), (Sheet.Sod((uint)x), p.Grass) })
                batch.Draw(sheet.Texture, new Rectangle(x, ground, wide, tall), picture with { Width = wide / Zoom, Height = tall / Zoom }, ink);
        }
    }

    /// <summary>Four of you, one for each thing you could be, with the best that only they can make.</summary>
    private void DrawClasses(View view, in Palette p)
    {
        for (var n = 0; n < Character.Classes.Count; n++)
        {
            var (who, place) = (Character.Classes[n], CardPlace(view, n));
            var isChosen = who == _leaning;
            var scene = place with { Height = Figure.Tall * CardZoom + 18 };
            var ground = scene.Bottom - 8;
            DrawBackdrop(scene, ground, p);
            if (!isChosen) pen.Box(scene.X, scene.Y, scene.Width, scene.Height, Pen.Panel * 0.45f);
            var where = new Vector2(scene.Center.X - Figure.Wide * CardZoom / 2, ground - Figure.Tall * CardZoom);
            DrawTrade(who, where);
            people.Draw(_looks, Wearing(who), isChosen ? 1 + (int)(_time * 7) % 4 : 0, where, 1, isChosen ? Color.White : new Color(200, 200, 210), CardZoom);
            pen.Box(place.X, scene.Bottom, place.Width, place.Bottom - scene.Bottom, isChosen ? Color.Lerp(Pen.Panel, Pen.Lit, 0.2f) : Inside);
            pen.Centred($"{n + 1} {Words.Of(who)}", place.Center.X, scene.Bottom, isChosen ? Pen.Lit : Pen.Ink);
            var (line, starts) = (0, Words.Start(who).Split(", "));
            foreach (var start in starts) pen.Centred(start, place.Center.X, scene.Bottom + 17 + 10 * line++, Pen.Good, Pen.Small);
            Frame(place, isChosen ? Pen.Lit : place.Contains(_mouse) ? Pen.Quiet : Dull);
        }

        var you = Character.Beginning(_leaning);
        var (x, y) = (Left(view) + Beside, CardPlace(view, 0).Bottom + 8);
        pen.Text(_leaning == CharacterClass.None ? "You choose this once. How you look you can always change." : Words.Mastery(_leaning), x, y, Pen.Lit);
        foreach (var kind in Character.Attributes)
        {
            y += 16;
            pen.Text(Words.Of(kind), x, y, Pen.Ink);
            DrawPips(pen, x + 70, y + 4, you[kind]);
            pen.Text($"{you[kind]}", x + 172, y, Pen.Lit);
            pen.Text(Words.Gives(you, kind), x + 196, y, Pen.Quiet);
        }
    }

    /// <summary>How much there is of an attribute out of all there can be. What everybody has is pale, and the rest green.</summary>
    internal static void DrawPips(Pen pen, int x, int y, int value)
    {
        for (var n = 0; n < Character.MostOfOne; n++) pen.Box(x + n * 6, y, 5, 8, n >= value ? Dull * 0.7f : n < Character.AtFirst ? Pen.Ink : Pen.Good);
    }

    private static Outfit Wearing(CharacterClass who) => who switch
    {
        CharacterClass.Warden => new(default, Grade.EnhancedIron, Grade.EnhancedIron, Grade.EnhancedIron),
        CharacterClass.Fighter => new(default, null, null, Grade.EnhancedIron),
        _ => default,
    };

    /// <summary>What they work with, behind them.</summary>
    private void DrawTrade(CharacterClass who, Vector2 where)
    {
        if (who == CharacterClass.Fighter) people.DrawWeapon(new Item(Gear.Sword, Grade.EnhancedIron), default, where + new Vector2(4, 20) * CardZoom, -MathF.PI / 2 - 0.12f, 1, CardZoom);
        if (who == CharacterClass.Smith)
            foreach (var head in new[] { false, true })
                batch.Draw(sheet.Texture, where + new Vector2(-14, 10), Sheet.Tool(Gear.Pick, head), head ? Sheet.ColourOf(Grade.EnhancedIron) : Color.White, 0, Vector2.Zero, CardZoom, SpriteEffects.FlipHorizontally, 0);
        if (who == CharacterClass.Builder)
            for (var n = 0; n < 5; n++)
                batch.Draw(sheet.Texture, where + new Vector2(n % 2 == 0 ? -16 : 16, (Figure.Tall - 8 * (n / 2 + 1)) * CardZoom), Sheet.Brick(true), Color.White, 0, Vector2.Zero, CardZoom, SpriteEffects.None, 0);
    }

    private void DrawLooks(View view)
    {
        foreach (var feature in Looks.Features)
        {
            var first = ChoicePlace(view, feature, 0);
            pen.Text(Words.Of(feature), first.X - Label, first.Center.Y - 9, feature == _feature ? Pen.Lit : Pen.Ink);
            for (var n = 0; n < Looks.Choices(feature); n++)
            {
                var place = ChoicePlace(view, feature, n);
                var isChosen = _looks[feature] == n;
                pen.Box(place.X, place.Y, place.Width, place.Height, isChosen ? Pen.Lit : place.Contains(_mouse) ? Pen.Ink : Dull);
                if (Figure.ColourOf(feature, n) is { } colour)
                {
                    pen.Box(place.X + 1, place.Y + 1, place.Width - 2, place.Height - 2, isChosen ? Pen.Panel : colour);
                    if (isChosen) pen.Box(place.X + 2, place.Y + 2, place.Width - 4, place.Height - 4, colour);
                    continue;
                }
                pen.Box(place.X + 1, place.Y + 1, place.Width - 2, place.Height - 2, isChosen ? Color.Lerp(Inside, Pen.Lit, 0.25f) : new Color(52, 56, 76));
                // Hair and beards are shown with nothing on top of them, whatever is worn now.
                var shown = _looks.With(feature, n);
                if (feature is Feature.Hair or Feature.Beard) shown = shown.With(Feature.Headwear, (int)Headwear.None);
                people.Draw(shown, default, 0, new Vector2(place.X + 2, place.Y + 1), 1, Color.White, 2, feature == Feature.Clothes ? BodyPart : HeadPart);
            }
        }
    }

    private void DrawButton(Rectangle place, string words, Color ink)
    {
        pen.Box(place.X, place.Y, place.Width, place.Height, Color.Lerp(Inside, ink, place.Contains(_mouse) ? 0.3f : 0.12f));
        Frame(place, ink * 0.5f);
        pen.Centred(words, place.Center.X, place.Y + 2, ink);
    }

    private void Frame(Rectangle place, Color ink)
    {
        pen.Box(place.X, place.Y, place.Width, 1, ink);
        pen.Box(place.X, place.Bottom - 1, place.Width, 1, ink);
        pen.Box(place.X, place.Y + 1, 1, place.Height - 2, ink);
        pen.Box(place.Right - 1, place.Y + 1, 1, place.Height - 2, ink);
    }

    /// <summary>Draws as much of a picture as fits in a frame.</summary>
    private void DrawWithin(Rectangle frame, Rectangle whole, Rectangle picture, Color ink)
    {
        var shown = Rectangle.Intersect(frame, whole);
        batch.Draw(sheet.Texture, shown, new Rectangle(
            picture.X + (shown.X - whole.X) * picture.Width / whole.Width, picture.Y + (shown.Y - whole.Y) * picture.Height / whole.Height,
            shown.Width * picture.Width / whole.Width, shown.Height * picture.Height / whole.Height), ink);
    }

    private static int Left(View view) => (view.Size.X - Wide) / 2;
    private static int Top(View view) => (view.Size.Y - Tall) / 2;
    private static Rectangle Portrait(View view) => new(Left(view), Top(view) + Below, PortraitWide, PortraitTall);
    private static Rectangle TabPlace(View view, int n) => new(Left(view) + Beside + n * 208, Top(view) + 4, 204, 21);
    private static Rectangle CardPlace(View view, int n) => new(Left(view) + Beside + n * (CardWide + 4), Top(view) + Below, CardWide, CardTall);
    private static Rectangle DicePlace(View view) => new(Left(view), Top(view) + Tall - 24, 106, 21);
    private static Rectangle LaterPlace(View view) => new(Left(view) + 112, Top(view) + Tall - 24, PortraitWide - 112, 21);
    private static Rectangle NextPlace(View view) => new(Left(view) + Wide - 220, Top(view) + Tall - 24, 220, 21);

    /// <summary>Colours are little squares in a row, and everything else has a picture and needs more room.</summary>
    private static Rectangle ChoicePlace(View view, Feature feature, int n)
    {
        var (x, y) = (Left(view) + Beside + Label, Top(view) + Below);
        foreach (var above in Looks.Features.TakeWhile(f => f != feature)) y += Figure.ColourOf(above, 0) is null ? 34 : 21;
        return Figure.ColourOf(feature, 0) is null ? new(x + n * 36, y, 35, 31) : new(x + n * 20, y, 19, 17);
    }
}

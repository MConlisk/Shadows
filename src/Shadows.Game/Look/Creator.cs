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
internal sealed class Creator(SpriteBatch batch, Sheet sheet, Art art, Pen pen, People people) : IPanel
{
    private const int Wide = 620, Tall = 340, Zoom = 4, PortraitWide = 192, PortraitTall = 262, Ground = 48;
    private const int Beside = PortraitWide + 16, Below = 32, CardWide = 100, CardTall = 164, CardZoom = 2, CardScene = 112;
    /// <summary>A picture to choose, and a colour, each with a little room after it.</summary>
    private const int PictureWide = 25, ColourTall = 15;
    private static readonly Color Dull = new(60, 52, 60), Inside = new(18, 16, 24), Shelf = new(74, 82, 104);

    /// <summary>The parts of somebody that each thing to choose shows on.</summary>
    private static Rectangle PartOf(Feature feature) => feature switch
    {
        Feature.Figure => new(28, 19, 23, 27),
        Feature.Top => new(28, 30, 23, 27),
        Feature.Legs => new(28, 37, 23, 27),
        _ => new(28, 12, 23, 24),
    };

    private readonly Vista _vista = new(batch, sheet, art);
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
        _looks = usual ?? you.Looks;
        (_onLooks, _feature, _facing) = (!_isNew, Feature.Skin, 1);
    }

    public void Close() => IsOpen = false;

    /// <summary>One tick. Returns what they settled on, once they have.</summary>
    public Creation? Step(Input input, Glass glass)
    {
        _time += Journey.Tick;
        var mouse = _mouse = glass.PixelAt(input.Mouse);
        bool Clicked(Rectangle place) => input.LeftClicked && place.Contains(mouse);

        if (Clicked(Portrait(glass))) _facing = -_facing;
        if (input.Tapped(Keys.R) || Clicked(DicePlace(glass))) _looks = Looks.Any(_random);
        if (Clicked(LaterPlace(glass))) Close();
        if (_isNew)
        {
            if (input.Tapped(Keys.Tab)) _onLooks = !_onLooks;
            for (var n = 0; n < 2; n++) if (Clicked(TabPlace(glass, n))) _onLooks = n == 1;
        }
        if (_onLooks) StepLooks(input, glass, mouse);
        else StepClass(input, glass, mouse);

        if (!input.Tapped(Keys.Enter) && !Clicked(NextPlace(glass))) return null;
        if (_isNew && !_onLooks) _onLooks = _leaning != CharacterClass.None;
        else if (_isNew && _leaning == CharacterClass.None) _onLooks = false;
        else return new Creation(_isNew ? _leaning : null, _looks);
        return null;
    }

    public void Draw(Journey journey, Glass glass, in Palette p)
    {
        pen.Box(0, 0, glass.Size.X, glass.Size.Y, Pen.Panel * 0.7f);
        var (left, top) = (Left(glass), Top(glass));
        pen.Board(new Rectangle(left - 10, top - 10, Wide + 20, Tall + 20));
        var big = pen.Width(journey.Name, 2 * Pen.Plain) <= PortraitWide;
        pen.Text(journey.Name, left, top + (big ? -4 : 6), Pen.Lit, big ? 2 * Pen.Plain : Pen.Plain);
        DrawPortrait(journey, glass, p);
        if (_isNew)
            for (var n = 0; n < 2; n++)
            {
                var (place, isHere) = (TabPlace(glass, n), _onLooks == (n == 1));
                pen.Plate(place, isHere ? "gold" : "brown", isHere ? new Color(150, 130, 120) : new Color(150, 150, 150));
                pen.Centred(n == 0 ? "class" : "looks", place.Center.X, place.Y + 2, isHere ? Pen.Lit : Pen.Quiet);
            }
        
        if (_onLooks) DrawLooks(glass);
        else DrawClasses(glass, p);

        DrawButton(DicePlace(glass), "R", "shuffle", Pen.Ink);
        DrawButton(LaterPlace(glass), "Esc", _isNew ? "later" : "back", Pen.Quiet);
        var isSettled = !_isNew || _leaning != CharacterClass.None;
        DrawButton(NextPlace(glass), isSettled ? "Enter" : null, !isSettled ? "choose a class" : !_onLooks ? "next" : _isNew ? "begin" : "done", isSettled ? Pen.Good : Pen.Quiet);
    }

    private void StepClass(Input input, Glass glass, Point mouse)
    {
        var all = Character.Classes;
        var at = (int)_leaning - 1;
        if (Grid.Arrows(input).Across is not 0 and var way) _leaning = all[at < 0 ? 0 : (at + way + all.Count) % all.Count];
        for (var n = 0; n < all.Count; n++) if (input.Tapped(Keys.D1 + n) || (input.LeftClicked && CardPlace(glass, n).Contains(mouse))) _leaning = all[n];
    }

    private void StepLooks(Input input, Glass glass, Point mouse)
    {
        var (across, down) = Grid.Arrows(input);
        _feature = (Feature)(((int)_feature + down + Looks.Features.Count) % Looks.Features.Count);
        var many = Looks.Choices(_feature);
        if (across != 0) _looks = _looks.With(_feature, (_looks[_feature] + across + many) % many);
        if (!input.LeftClicked) return;
        foreach (var feature in Looks.Features)
            for (var n = 0; n < Looks.Choices(feature); n++)
                if (ChoicePlace(glass, feature, n).Contains(mouse)) (_feature, _looks) = (feature, _looks.With(feature, n));
    }

    /// <summary>You, close to, somewhere like where you are standing.</summary>
    private void DrawPortrait(Journey journey, Glass glass, in Palette p)
    {
        var place = Portrait(glass);
        var ground = place.Bottom - Ground;
        var kind = Country.Of(journey.ColumnAt(journey.Body.Column).Ground.Biome).Tree ?? Land.TreesOf(journey.Here);
        _vista.Draw(place, ground, 2, p, (kind, 40));
        _vista.Plant(place, "bush/1", 164, ground + 2, 2, Blocks.CoverInk(Tile.Turf, p));
        // Standing a while, then walking a while, so that both can be seen.
        var isWalking = _time % 6 > 3;
        var foot = new Vector2(place.Center.X, ground + 2);
        people.Draw(new Guise(_looks, HasLantern: true), isWalking ? Act.Walk : Act.Stand, (int)(_time * (isWalking ? 11 : 5)), foot, _facing, Color.White, Zoom);
        var who = _isNew ? _leaning : journey.Character.Class;
        if (who != CharacterClass.None) pen.Centred(_isNew ? Words.Of(who) : Words.Standing(journey.Character), place.Center.X, place.Bottom - 20, Pen.Ink);
        Frame(place, Pen.Lit * 0.6f);
    }

    /// <summary>Four of you, one for each thing you could be, with the best that only they can make.</summary>
    private void DrawClasses(Glass glass, in Palette p)
    {
        for (var n = 0; n < Character.Classes.Count; n++)
        {
            var (who, place) = (Character.Classes[n], CardPlace(glass, n));
            var (isChosen, scene) = (who == _leaning, place with { Height = CardScene });
            var ground = scene.Bottom - 16;
            _vista.Draw(scene, ground, 1, p);
            if (who == CharacterClass.Builder) DrawWall(scene, ground);
            people.Draw(new Guise(_looks, Wearing(who)), isChosen ? Act.Strike : Act.Stand, (int)(_time * (isChosen ? 9 : 5)), new Vector2(scene.Center.X, ground + 1), 1, isChosen ? Color.White : new Color(200, 200, 210), CardZoom, within: scene);
            if (!isChosen) pen.Box(scene.X, scene.Y, scene.Width, scene.Height, Pen.Panel * 0.35f);
            pen.Box(place.X, scene.Bottom, place.Width, place.Bottom - scene.Bottom, isChosen ? Color.Lerp(Pen.Panel, Pen.Lit, 0.2f) : Inside);
            pen.Centred(Words.Of(who), place.Center.X, scene.Bottom + 1, isChosen ? Pen.Lit : Pen.Ink);
            var line = 0;
            foreach (var start in Words.Start(who).Split(", ")) pen.Centred(start, place.Center.X, scene.Bottom + 18 + 10 * line++, Pen.Good, Pen.Small);
            Frame(place, isChosen ? Pen.Lit : place.Contains(_mouse) ? Pen.Quiet : Dull);
        }

        var you = Character.Beginning(_leaning);
        var (x, y) = (Left(glass) + Beside, CardPlace(glass, 0).Bottom + 8);
        if (_leaning != CharacterClass.None) pen.Text(Words.Mastery(_leaning), x, y, Pen.Lit);
        y += 4;
        foreach (var kind in Character.Attributes)
        {
            y += 16;
            pen.Text(Words.Of(kind), x, y, Pen.Ink);
            DrawPips(pen, x + 70, y + 4, you[kind]);
            pen.Text(Words.Gives(you, kind), x + 176, y, Pen.Quiet);
        }
    }

    /// <summary>How much there is of an attribute out of all there can be. What everybody has is pale, and the rest green.</summary>
    internal static void DrawPips(Pen pen, int x, int y, int value)
    {
        for (var n = 0; n < Character.MostOfOne; n++) pen.Box(x + n * 6, y, 5, 8, n >= value ? Dull * 0.7f : n < Character.AtFirst ? Pen.Ink : Pen.Good);
    }

    private static Outfit Wearing(CharacterClass who) => who switch
    {
        CharacterClass.Warden => new(new Item(Gear.Spear, Grade.EnhancedIron), Grade.EnhancedIron, Grade.EnhancedIron, Grade.EnhancedIron),
        CharacterClass.Fighter => new(new Item(Gear.Sword, Grade.EnhancedIron), null, null, Grade.EnhancedIron),
        CharacterClass.Smith => new(new Item(Gear.Pick, Grade.EnhancedIron), null, null, null),
        _ => new(new Item(Gear.Axe, Grade.Iron), null, null, null),
    };

    /// <summary>What a builder has got done so far.</summary>
    private void DrawWall(Rectangle scene, int ground)
    {
        for (var x = 0; x < 2; x++)
            for (var up = 0; up < 3 - x; up++)
                batch.Draw(art.Texture, new Rectangle(scene.X + x * 16, ground - (up + 1) * 16, 16, 16), art.Wall("wall/brick", x, up), Color.White);
    }

    private void DrawLooks(Glass glass)
    {
        var around = Looks.Features.Where(f => f == _feature).Select(f => Rectangle.Union(ChoicePlace(glass, f, 0), ChoicePlace(glass, f, Looks.Choices(f) - 1))).First();
        around.Inflate(3, 3);
        Frame(around, Pen.Lit * 0.45f);
        foreach (var feature in Looks.Features)
            for (var n = 0; n < Looks.Choices(feature); n++)
            {
                var place = ChoicePlace(glass, feature, n);
                var isChosen = _looks[feature] == n;
                pen.Box(place.X, place.Y, place.Width, place.Height, isChosen ? Pen.Lit : place.Contains(_mouse) ? Pen.Ink : Dull);
                var (inside, rim) = (place, isChosen ? 2 : 1);
                inside.Inflate(-rim, -rim);
                if (people.Wardrobe.ColourOf(feature, n) is { } colour)
                {
                    pen.Box(inside.X, inside.Y, inside.Width, inside.Height, colour.A == 0 ? Inside : colour);
                    if (colour.A == 0) for (var x = 2; x < inside.Height - 2; x++) pen.Box(inside.Center.X - inside.Height / 2 + x, inside.Bottom - 1 - x, 1, 1, Pen.Bad);
                    continue;
                }
                pen.Box(place.X + 1, place.Y + 1, place.Width - 2, place.Height - 2, isChosen ? Color.Lerp(Shelf, Pen.Lit, 0.35f) : Shelf);
                // Hair and ears are shown with nothing on top of them, whatever is worn now.
                var shown = _looks.With(feature, n).With(Feature.Cape, 0);
                if (feature is Feature.Hair or Feature.Ears or Feature.Figure) shown = shown.With(Feature.Hat, 0);
                people.DrawPart(new Guise(shown), PartOf(feature), new Vector2(place.X + 1, place.Y + 1), Color.White);
            }
        var cape = ChoicePlace(glass, Feature.Cape, 0);
        pen.Text("cape", cape.X - 36, cape.Y - 2, Pen.Quiet);
    }

    private void DrawButton(Rectangle place, string? key, string words, Color ink)
    {
        pen.Plate(place, "brown", place.Contains(_mouse) ? Color.White : new Color(170, 170, 170));
        if (key is null) pen.Centred(words, place.Center.X, place.Y + 2, ink);
        else pen.Hints([(key, words)], place.Center.X, place.Y + 3, ink);
    }

    private void Frame(Rectangle place, Color ink)
    {
        pen.Box(place.X, place.Y, place.Width, 1, ink);
        pen.Box(place.X, place.Bottom - 1, place.Width, 1, ink);
        pen.Box(place.X, place.Y + 1, 1, place.Height - 2, ink);
        pen.Box(place.Right - 1, place.Y + 1, 1, place.Height - 2, ink);
    }

    private static int Left(Glass glass) => (glass.Size.X - Wide) / 2;
    private static int Top(Glass glass) => (glass.Size.Y - Tall) / 2;
    private static Rectangle Portrait(Glass glass) => new(Left(glass), Top(glass) + Below, PortraitWide, PortraitTall);
    private static Rectangle TabPlace(Glass glass, int n) => new(Left(glass) + Beside + n * 208, Top(glass) + 4, 204, 21);
    private static Rectangle CardPlace(Glass glass, int n) => new(Left(glass) + Beside + n * (CardWide + 4), Top(glass) + Below, CardWide, CardTall);
    private static Rectangle DicePlace(Glass glass) => new(Left(glass), Top(glass) + Tall - 24, 106, 21);
    private static Rectangle LaterPlace(Glass glass) => new(Left(glass) + 112, Top(glass) + Tall - 24, PortraitWide - 112, 21);
    private static Rectangle NextPlace(Glass glass) => new(Left(glass) + Wide - 220, Top(glass) + Tall - 24, 220, 21);

    /// <summary>Whatever goes together is side by side, pictures first and then their colours.</summary>
    private static Rectangle ChoicePlace(Glass glass, Feature feature, int n)
    {
        const int head = 26, body = 29, half = 14, across = 133;
        var (x, y) = (Left(glass) + Beside, Top(glass) + Below);
        return feature switch
        {
            Feature.Figure => Picture(0, 0, body),
            Feature.Skin => new(x + 62 + n * 27, y, 26, body),
            Feature.Ears => Picture(290, 0, head),
            Feature.Hair => Picture(0, 37, head),
            Feature.HairColour => new(x + n * PictureWide, y + 65, PictureWide - 1, ColourTall),
            Feature.Hat => Picture(0, 90, head),
            Feature.HatColour => new(x + n * PictureWide, y + 118, PictureWide - 1, ColourTall),
            Feature.Top => Picture(0, 143, body),
            Feature.TopColour => Dye(143),
            Feature.Legs => Picture(0, 180, body),
            Feature.LegsColour => Dye(180),
            _ => new(x + 40 + n * 22, y + 218, 21, ColourTall),
        };

        Rectangle Picture(int from, int down, int tall) => new(x + from + n * (PictureWide + (feature is Feature.Hair or Feature.Hat ? 0 : 1)), y + down, PictureWide, tall);
        Rectangle Dye(int down) => new(x + across + n % 8 * 33, y + down + n / 8 * (half + 1), 32, half);
    }
}

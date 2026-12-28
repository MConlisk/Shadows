using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>What the overlay needs to know that the journey itself doesn't.</summary>
internal readonly record struct HudState(Dial Dial, Turning? Turning, Tile[] Belt, int Held, Claim? Home, string? Message, bool Help, string? Speed);

/// <summary>The lock along the top, the belt along the bottom, and a line of words when something happens.</summary>
internal sealed class Hud : IDisposable
{
    private const int DialWide = 40;
    /// <summary>The size each face was drawn at. At any other the pixels smear, and a 7 starts to look like a 1.</summary>
    private const int Plain = 16, Small = 9;
    private static readonly Color Ink = new(236, 232, 220), Quiet = new(168, 170, 186), Lit = new(255, 214, 120), HomeInk = new(130, 226, 170);

    private readonly SpriteBatch _batch;
    private readonly Sheet _sheet;
    private readonly FontSystem _plain = Face("VT323.ttf"), _small = Face("Tiny5.ttf");
    private readonly double[] _rolls = new double[DimensionId.Dials];
    private bool _rolled;

    public Hud(SpriteBatch batch, Sheet sheet) => (_batch, _sheet) = (batch, sheet);

    public void Draw(Journey journey, View view, in HudState s, Func<DimensionId, Palette> paletteOf, double dt)
    {
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawLock(journey, view, s, dt);
        DrawBelt(journey, view, s, paletteOf);
        if (s.Message is { } words)
        {
            var lines = Wrap(words, view.Size.X - 40).ToArray();
            for (var n = 0; n < lines.Length; n++) Centred(lines[n], view.Size.X / 2, view.Size.Y - 56 - (lines.Length - 1 - n) * Plain, Plain, Ink);
        }
        if (s.Speed is { } speed) Text(speed, 6, 66, Plain, Ink);
        if (s.Help) DrawHelp(view);
        _batch.End();
    }

    public void Dispose()
    {
        _plain.Dispose();
        _small.Dispose();
    }

    private static FontSystem Face(string file)
    {
        using var from = typeof(Hud).Assembly.GetManifestResourceStream(file) ?? throw new InvalidOperationException($"{file} is missing from the build.");
        using var copy = new MemoryStream();
        from.CopyTo(copy);
        var face = new FontSystem();
        face.AddFont(copy.ToArray());
        return face;
    }

    private void DrawLock(Journey journey, View view, in HudState s, double dt)
    {
        var heading = journey.Curtain.Heading;
        var left = (view.Size.X - DimensionId.Dials * DialWide) / 2;
        Box(left - 4, 0, DimensionId.Dials * DialWide + 8, s.Home is null ? 52 : 62, new Color(14, 14, 24) * 0.72f);
        for (var n = 0; n < DimensionId.Dials; n++)
        {
            var dial = (Dial)n;
            var x = left + n * DialWide;
            var chosen = dial == s.Dial;
            var target = heading[dial] + (chosen && s.Turning is { } t ? t.Way * journey.Curtain.TowardNext * 0.8 : 0);
            _rolls[n] = _rolled ? _rolls[n] + (target - _rolls[n]) * (1 - Math.Exp(-dt * 12)) : target;

            Centred(dial.ToString(), x + DialWide / 2, 2, Small, chosen ? Lit : Quiet);
            var window = new Rectangle(x + 9, 14, DialWide - 18, 18);
            Box(window.X - 1, window.Y - 1, window.Width + 2, window.Height + 2, chosen ? Lit : new Color(70, 72, 92));
            Box(window.X, window.Y, window.Width, window.Height, new Color(26, 26, 40));
            // The notches either side peek in as the tumbler rolls.
            var near = (int)Math.Round(_rolls[n]);
            for (var notch = near - 1; notch <= near + 1; notch++)
            {
                if (notch is < 0 or >= DimensionId.Notches) continue;
                var off = (notch - _rolls[n]) * -15;
                var fade = (float)Math.Clamp(1 - Math.Abs(off) / 11, 0, 1);
                if (fade > 0.02) Centred($"{notch:X}", x + DialWide / 2, window.Y + 1 + (int)Math.Round(off), Plain, (chosen ? Lit : Ink) * fade);
            }
            if (s.Home?.Dimension is not { } home) continue;
            // Which way this dial must go to open your own dimension, and how far.
            var apart = home[dial] - heading[dial];
            Centred(apart == 0 ? "=" : apart > 0 ? $"+{apart}" : $"{apart}", x + DialWide / 2, 35, Small, apart == 0 ? HomeInk * 0.7f : HomeInk);
        }
        _rolled = true;

        var line = s.Home is null ? 34 : 44;
        var word = $"{s.Dial}: {DialWords.Of(s.Dial, heading[s.Dial])}";
        Centred(word, view.Size.X / 2, line, Plain, Lit);
        var here = journey.Here;
        var whose = journey.Ground is not { } claim ? "wild" : claim.Holder == journey.Name ? "yours" : $"{claim.Holder}'s";
        Text($"{here}  {whose}", 6, view.Size.Y - 19, Plain, Ink);
        if (!journey.Curtain.IsWhole) Text($"{heading}  ahead", 6, view.Size.Y - 33, Plain, Quiet);
        if (s.Home is { } goal)
        {
            var clicks = here.ClicksTo(goal.Dimension);
            var walk = Land.Between(journey.Body.Column, goal.X);
            var way = Math.Abs(walk) < 3 ? "right here" : $"{Math.Abs(walk)} {(walk < 0 ? "west" : "east")}";
            var note = clicks == 0 ? $"Home: {way}" : $"Home: {clicks} {(clicks == 1 ? "click" : "clicks")}, {way}";
            Text(note, view.Size.X - 6 - Width(note, Plain), view.Size.Y - 19, Plain, HomeInk);
        }
    }

    private void DrawBelt(Journey journey, View view, in HudState s, Func<DimensionId, Palette> paletteOf)
    {
        const int slot = 24;
        var p = paletteOf(journey.Here);
        var left = (view.Size.X - s.Belt.Length * slot) / 2;
        for (var n = 0; n < s.Belt.Length; n++)
        {
            var (x, y) = (left + n * slot, view.Size.Y - slot - 4);
            var count = journey.Has(s.Belt[n]);
            Box(x, y, slot - 2, slot - 2, n == s.Held ? Lit : new Color(60, 62, 82));
            Box(x + 1, y + 1, slot - 4, slot - 4, new Color(18, 18, 30));
            var fade = count > 0 ? 1f : 0.28f;
            var (from, ink) = s.Belt[n] switch
            {
                Tile.Dirt => (Sheet.Earth(1), p.Earth),
                Tile.Sand => (Sheet.Sand(1), new Color(228, 206, 148)),
                Tile.Stone => (Sheet.Rock(1), p.Rock),
                Tile.Deepstone => (Sheet.Rock(1), p.DeepRock),
                Tile.Wood => (Sheet.Planks(0), Color.White),
                Tile.ClaimStone => (Sheet.ClaimStone, Color.White),
                _ => (Sheet.Rock(1), p.DeepRock),
            };
            _batch.Draw(_sheet.Texture, new Rectangle(x + 3, y + 3, 16, 16), from, ink * fade);
            if (s.Belt[n].IsOre()) _batch.Draw(_sheet.Texture, new Rectangle(x + 3, y + 3, 16, 16), Sheet.Ore(0), Sheet.OreColour(s.Belt[n]) * fade);
            if (count > 0 && s.Belt[n] != Tile.ClaimStone) Text($"{count}", x + slot - 4 - Width($"{count}", Small), y + slot - 13, Small, Ink);
        }
    }

    private void DrawHelp(View view)
    {
        string[] lines =
        [
            "A D  walk        Space  jump        Shift  run",
            "Q E  choose a dial",
            "R F  hold while walking to turn it: walk through shadow",
            "Walk without R or F to stay in this dimension",
            "Left click  dig        Right click  build        1-9  what to build with",
            "C  take out your claim stone, then right click to claim land",
            "T  practice strangers      F11  full screen      Esc  save and leave",
            "H  hide or show this",
        ];
        var (w, h) = (472, lines.Length * 16 + 14);
        var (x, y) = ((view.Size.X - w) / 2, (view.Size.Y - h) / 2 + 4);
        Box(x, y, w, h, new Color(14, 14, 24) * 0.84f);
        for (var n = 0; n < lines.Length; n++) Centred(lines[n], view.Size.X / 2, y + 7 + n * 16, Plain, n == 2 ? Lit : Ink);
    }

    private IEnumerable<string> Wrap(string words, int most)
    {
        var line = "";
        foreach (var word in words.Split(' '))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && Width(longer, Plain) > most)
            {
                yield return line;
                longer = word;
            }
            line = longer;
        }
        yield return line;
    }

    private void Box(int x, int y, int w, int h, Color ink) => _batch.Draw(_sheet.Texture, new Rectangle(x, y, w, h), Sheet.White, ink);

    private SpriteFontBase Font(int size) => (size == Small ? _small : _plain).GetFont(size);

    private int Width(string words, int size) => (int)MathF.Ceiling(Font(size).MeasureString(words).X);

    private void Centred(string words, int middle, int y, int size, Color ink) => Text(words, middle - Width(words, size) / 2, y, size, ink);

    private void Text(string words, int x, int y, int size, Color ink)
    {
        var font = Font(size);
        _batch.DrawString(font, words, new Vector2(x + 1, y + 1), Color.Black * (0.55f * ink.A / 255f));
        _batch.DrawString(font, words, new Vector2(x, y), ink);
    }
}

using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>Words and plain boxes.</summary>
internal sealed class Pen(SpriteBatch batch, Sheet sheet, Pieces panes) : IDisposable
{
    /// <summary>The size each face was drawn at. At any other the pixels smear, and a 7 starts to look like a 1.</summary>
    public const int Plain = 16, Small = 9;
    public static readonly Color Ink = new(236, 232, 220), Quiet = new(168, 170, 186), Lit = new(255, 214, 120), Good = new(130, 226, 170), Bad = new(255, 120, 104);
    public static readonly Color Panel = new(14, 14, 24);

    private readonly FontSystem _plain = Face("VT323.ttf"), _small = Face("Tiny5.ttf");

    public SpriteBatch Batch => batch;

    public void Box(int x, int y, int w, int h, Color ink) => batch.Draw(sheet.Texture, new Rectangle(x, y, w, h), Sheet.White, ink);

    /// <summary>What there is to be drawn on the glass besides.</summary>
    public Pieces Panes => panes;

    /// <summary>Dark boards, with an edge, for anything to be put on.</summary>
    public void Board(Rectangle place, float fade = 1) => Lay(panes["boards"], place, 8, new Color(104, 88, 86) * fade);

    /// <summary>Something to press, or a place to put something.</summary>
    /// <param name="colour">One of the plates there are: red, blue, green, gold or brown.</param>
    public void Plate(Rectangle place, string colour, Color ink) => Lay(panes[$"plate/{colour}"], place, 5, ink);

    public void Cell(Rectangle place, Color ink) => Lay(panes["cell"], place, 5, ink);

    public void Piece(string name, Vector2 at, Color ink) => batch.Draw(panes.Texture, at, panes[name], ink);

    /// <summary>As much of a piece as something has left: so many of its columns from the left, or of its rows from the bottom.</summary>
    public void Share(string name, Vector2 at, double share, bool isUpright, Color ink)
    {
        var (whole, left) = (panes[name], Math.Clamp(share, 0, 1));
        var (wide, tall) = isUpright ? (whole.Width, (int)Math.Ceiling(whole.Height * left)) : ((int)Math.Ceiling(whole.Width * left), whole.Height);
        batch.Draw(panes.Texture, at + new Vector2(0, whole.Height - tall), new Rectangle(whole.X, whole.Bottom - tall, wide, tall), ink);
    }

    /// <summary>What to press, as it looks where it is pressed, instead of words about it. Returns how wide that is.</summary>
    /// <param name="key">What is on the key, or one of <see cref="LeftButton"/> and <see cref="RightButton"/>.</param>
    public int Key(string key, int x, int y, float fade = 1)
    {
        if (key is LeftButton or RightButton)
        {
            Box(x + 1, y, 9, 14, KeyEdge * fade);
            Box(x, y + 1, 11, 12, KeyEdge * fade);
            Box(x + 1, y + 1, 9, 12, KeyFace * fade);
            Box(x + (key == LeftButton ? 1 : 6), y + 1, 4, 5, Bad * fade);
            Box(x + 5, y + 1, 1, 5, KeyEdge * fade);
            Box(x + 1, y + 6, 9, 1, KeyEdge * fade);
            return 11;
        }
        var wide = Math.Max(13, Width(key, Small) + 6);
        Box(x, y, wide, 14, KeyEdge * fade);
        Box(x + 1, y + 1, wide - 2, 10, KeyFace * fade);
        Box(x + 1, y + 11, wide - 2, 2, KeySide * fade);
        Print(key, x + (wide + 1) / 2, y + 2, KeyInk * fade, Small);
        return wide;
    }

    /// <summary>Keys, and in a word or two what they do. Returns how wide it all is.</summary>
    /// <param name="keys">With a space between one and the next.</param>
    public int Hint(string keys, string does, int x, int y, Color ink)
    {
        var at = x;
        foreach (var key in keys.Split(' ')) at += Key(key, at, y, ink.A / 255f) + 1;
        Text(does, at + 4, y - 1, ink);
        return at + 4 + Width(does) - x;
    }

    public int HintWidth(string keys, string does) => keys.Split(' ').Sum(key => (key is LeftButton or RightButton ? 11 : Math.Max(13, Width(key, Small) + 6)) + 1) + 4 + Width(does);

    /// <summary>Several of those in a row, with the middle of it at a place.</summary>
    public void Hints(IReadOnlyCollection<(string Keys, string Does)> all, int middle, int y, Color ink)
    {
        const int between = 14;
        var x = middle - (all.Sum(h => HintWidth(h.Keys, h.Does) + between) - between) / 2;
        foreach (var (keys, does) in all) x += Hint(keys, does, x, y, ink) + between;
    }

    public const string LeftButton = "left", RightButton = "right";
    private static readonly Color KeyFace = new(232, 222, 200), KeySide = new(166, 150, 128), KeyEdge = new(28, 20, 24), KeyInk = new(52, 38, 40);

    /// <summary>Corners stay as they are, and what is between them goes on for as long as it has to.</summary>
    private void Lay(Rectangle from, Rectangle to, int edge, Color ink)
    {
        foreach (var (y, down, atY) in Along(from.Height, to.Height))
            foreach (var (x, across, atX) in Along(from.Width, to.Width))
                batch.Draw(panes.Texture, new Rectangle(to.X + atX, to.Y + atY, across, down), new Rectangle(from.X + x, from.Y + y, across, down), ink);

        IEnumerable<(int From, int Long, int At)> Along(int whole, int most)
        {
            var near = Math.Min(edge, most / 2);
            yield return (0, near, 0);
            var middle = whole - 2 * edge;
            for (var at = near; at < most - near; at += middle) yield return (edge, Math.Min(middle, most - near - at), at);
            yield return (whole - near, near, most - near);
        }
    }

    public int Width(string words, int size = Plain) => (int)MathF.Ceiling(Font(size).MeasureString(words).X);

    public void Centred(string words, int middle, int y, Color ink, int size = Plain) => Text(words, middle - Width(words, size) / 2, y, ink, size);

    public void Text(string words, int x, int y, Color ink, int size = Plain)
    {
        var font = Font(size);
        batch.DrawString(font, words, new Vector2(x + 1, y + 1), Color.Black * (0.55f * ink.A / 255f));
        batch.DrawString(font, words, new Vector2(x, y), ink);
    }

    /// <summary>Dark words on something pale, with no shadow under them.</summary>
    public void Print(string words, int middle, int y, Color ink, int size = Plain) => batch.DrawString(Font(size), words, new Vector2(middle - Width(words, size) / 2, y), ink);

    public IEnumerable<string> Wrap(string words, int most, int size = Plain)
    {
        var line = "";
        foreach (var word in words.Split(' '))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && Width(longer, size) > most)
            {
                yield return line;
                longer = word;
            }
            line = longer;
        }
        yield return line;
    }

    public void Dispose()
    {
        panes.Dispose();
        _plain.Dispose();
        _small.Dispose();
    }

    private SpriteFontBase Font(int size) => (size == Small ? _small : _plain).GetFont(size);

    private static FontSystem Face(string file)
    {
        using var from = typeof(Pen).Assembly.GetManifestResourceStream(file) ?? throw new InvalidOperationException($"{file} is missing from the build.");
        using var copy = new MemoryStream();
        from.CopyTo(copy);
        var face = new FontSystem();
        face.AddFont(copy.ToArray());
        return face;
    }
}

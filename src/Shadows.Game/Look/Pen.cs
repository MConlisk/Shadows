using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>Words and plain boxes.</summary>
internal sealed class Pen(SpriteBatch batch, Sheet sheet) : IDisposable
{
    /// <summary>The size each face was drawn at. At any other the pixels smear, and a 7 starts to look like a 1.</summary>
    public const int Plain = 16, Small = 9;
    public static readonly Color Ink = new(236, 232, 220), Quiet = new(168, 170, 186), Lit = new(255, 214, 120), Good = new(130, 226, 170), Bad = new(255, 120, 104);
    public static readonly Color Panel = new(14, 14, 24);

    private readonly FontSystem _plain = Face("VT323.ttf"), _small = Face("Tiny5.ttf");

    public SpriteBatch Batch => batch;

    public void Box(int x, int y, int w, int h, Color ink) => batch.Draw(sheet.Texture, new Rectangle(x, y, w, h), Sheet.White, ink);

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

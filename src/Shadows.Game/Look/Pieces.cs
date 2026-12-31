using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>Many pictures in one, and where each of them is. tools/Shadows.Art makes them out of the art packs.</summary>
internal sealed class Pieces : IDisposable
{
    private readonly Dictionary<string, Rectangle> _places = [];

    /// <param name="name">What both of its files are called.</param>
    public Pieces(GraphicsDevice device, string name)
    {
        using (var list = Open($"{name}.txt"))
        using (var lines = new StreamReader(list))
            while (lines.ReadLine() is { } line)
                if (line.Split(' ') is [var piece, .. { Length: 4 } four] && four.Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray() is [var x, var y, var w, var h]) _places[piece] = new Rectangle(x, y, w, h);
        using var picture = Open($"{name}.png");
        Texture = Texture2D.FromStream(device, picture, DefaultColorProcessors.PremultiplyAlpha);
    }

    public Texture2D Texture { get; }

    public Rectangle this[string name] => _places.TryGetValue(name, out var place) ? place : throw new ArtMissingException($"picture of '{name}'");

    public Rectangle? Find(string name) => _places.TryGetValue(name, out var place) ? place : null;

    /// <summary>One of a row of pictures that are all as wide as each other.</summary>
    /// <param name="n">Which of them, going round and round.</param>
    public Rectangle One(string name, int wide, int n)
    {
        var row = this[name];
        var many = row.Width / wide;
        return new(row.X + (n % many + many) % many * wide, row.Y, wide, row.Height);
    }

    public void Dispose() => Texture.Dispose();

    public static Stream Open(string file) => typeof(Pieces).Assembly.GetManifestResourceStream(file) ?? throw new ArtMissingException(file);
}

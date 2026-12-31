using System.Text;

namespace Shadows.Art;

/// <summary>Many pictures in one, so that the game can draw all of the land without changing from one to another, and a list of where each of them is.</summary>
internal sealed class Atlas(int wide)
{
    /// <summary>Clear space between one and the next.</summary>
    private const int Gap = 1;

    private readonly List<(string Name, Ink Ink)> _all = [];
    private readonly HashSet<string> _names = [];

    public void Add(string name, Ink ink)
    {
        if (!_names.Add(name)) throw new ArtException($"There are two pictures called {name} to go in the atlas.");
        if (ink.Wide > wide) throw new ArtException($"{name} is too wide.");
        _all.Add((name, ink));
    }

    /// <summary>Lays them out in rows, the tallest first.</summary>
    public (Ink Picture, string List) Lay()
    {
        var (x, y, tall) = (0, 0, 0);
        var places = new List<(string Name, Ink Ink, int X, int Y)>();
        foreach (var (name, ink) in _all.OrderByDescending(a => a.Ink.Tall).ThenByDescending(a => a.Ink.Wide).ThenBy(a => a.Name, StringComparer.Ordinal))
        {
            if (x + ink.Wide > wide) (x, y, tall) = (0, y + tall + Gap, 0);
            places.Add((name, ink, x, y));
            (x, tall) = (x + ink.Wide + Gap, Math.Max(tall, ink.Tall));
        }
        var picture = new Ink(wide, y + tall);
        var list = new StringBuilder();
        foreach (var (name, ink, px, py) in places)
        {
            picture.Put(ink, px, py);
            list.Append($"{name} {px} {py} {ink.Wide} {ink.Tall}\n");
        }
        return (picture, list.ToString());
    }
}

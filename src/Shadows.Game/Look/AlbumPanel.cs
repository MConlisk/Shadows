using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Your snapshots, to step into.</summary>
internal sealed class AlbumPanel(SpriteBatch batch, Pen pen, Pictures pictures, Func<Core.Dimensions.DimensionId, Palette> paletteOf) : IPanel
{
    private const int Across = 4, Top = 62, Edge = 12, Gap = 6, CardWide = 2 * Pictures.Wide + 2, CardTall = 2 * Pictures.Tall + 2 + 20, Head = 22;
    private const int Wide = Across * CardWide + (Across - 1) * Gap + 2 * Edge, Down = Album.Most / Across;

    private Lands? _lands;
    private Func<Snapshot, bool> _isTheirs = _ => false;
    private int _chosen;
    /// <summary>The one that is about to be thrown away, if it is said twice.</summary>
    private int? _parting;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey)
    {
        (IsOpen, _chosen, _parting) = (true, 0, null);
        pictures.Clear();
    }

    public void Close() => IsOpen = false;

    /// <summary>Takes in the land, and whose is whose.</summary>
    public void Know(Lands lands, Func<Snapshot, bool> isTheirs) => (_lands, _isTheirs) = (lands, isTheirs);

    /// <summary>What they want done just now: a snapshot taken, one stepped into, or one thrown away.</summary>
    public (bool Capture, int? LookInto, int? Discard) Step(Input input, View view, Journey journey)
    {
        var all = journey.Album.All;
        var under = Enumerable.Range(0, all.Count).Cast<int?>().FirstOrDefault(n => Place(view, n!.Value).Contains(view.PixelAt(input.Mouse)));
        if (Grid.Arrows(input) is var way && way != default) _chosen = Grid.Toward(Enumerable.Range(0, all.Count).ToArray(), _chosen, n => Place(view, n), way);
        else if (input.MouseMoved && under is { } over) _chosen = over;
        _chosen = Math.Clamp(_chosen, 0, all.Count - 1);
        if (_parting != _chosen) _parting = null;

        if (input.Tapped(Keys.N)) return (true, null, null);
        if (input.Tapped(Keys.Enter) || (input.LeftClicked && under is not null)) return (false, _chosen, null);
        if (_chosen == 0 || !(input.Tapped(Keys.Delete) || (input.RightClicked && under is not null))) return default;
        if (_parting is null)
        {
            _parting = _chosen;
            return default;
        }
        _parting = null;
        return (false, null, _chosen);
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        if (_lands is not { } lands) return;
        var (all, left) = (journey.Album.All, Left(view));
        var tall = Head + Down * (CardTall + Gap) + 12;
        pen.Box(left, Top, Wide, tall, Pen.Panel * 0.94f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Text($"Your snapshots, {all.Count} of {Album.Most}", left + Edge, Top + 3, Pen.Lit);
        var take = journey.Album.IsFull ? "no room for more" : "N  take one here";
        pen.Text(take, left + Wide - Edge - pen.Width(take), Top + 3, journey.Album.IsFull ? Pen.Quiet : Pen.Good);
        for (var n = 0; n < Album.Most; n++)
        {
            var place = Place(view, n);
            var isChosen = n == _chosen && n < all.Count;
            pen.Box(place.X, place.Y, place.Width, 2 * Pictures.Tall + 2, isChosen ? Pen.Lit : new Color(60, 62, 82) * (n < all.Count ? 1 : 0.4f));
            var inside = new Rectangle(place.X + 1, place.Y + 1, 2 * Pictures.Wide, 2 * Pictures.Tall);
            pen.Box(inside.X, inside.Y, inside.Width, inside.Height, new Color(18, 18, 30));
            if (n >= all.Count) continue;
            if (pictures.Of(all[n], lands, paletteOf) is { } picture) batch.Draw(picture, inside, Color.White);
            var isGoing = n == _parting;
            pen.Text(isGoing ? "again: throw it away" : Words.Of(all[n], lands.Town, _isTheirs(all[n])), place.X + 1, inside.Bottom + 1, isGoing ? Pen.Bad : isChosen ? Pen.Lit : Pen.Ink, Pen.Small);
            pen.Text(Words.Whereabouts(all[n].Dimension), place.X + 1, inside.Bottom + 10, Pen.Quiet, Pen.Small);
        }
        pen.Centred("Click one, or Enter, to step into it. Delete or right click throws one away.", left + Wide / 2, Top + tall - 14, Pen.Quiet, Pen.Small);
    }

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle Place(View view, int n) => new(Left(view) + Edge + n % Across * (CardWide + Gap), Top + Head + n / Across * (CardTall + Gap), CardWide, CardTall);
}

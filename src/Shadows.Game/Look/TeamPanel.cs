using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Who you play with, who else you could, and the stronghold your claim stones make together.</summary>
internal sealed class TeamPanel(Pen pen) : IPanel
{
    private const int Wide = 500, Edge = 12, Line = 15, Top = 66, First = Top + 26, Half = (Wide - 2 * Edge) / 2 - 8, Shown = 8, BarTall = 10;

    /// <summary>One for each stone in a stronghold.</summary>
    private static readonly Color[] Inks = [Pen.Lit, new(108, 188, 232), new(236, 128, 112), new(150, 214, 128), new(190, 150, 236), new(240, 170, 96), new(110, 214, 200), new(232, 150, 196)];

    private IReadOnlyList<Person> _company = [];
    private Stronghold? _home;
    /// <summary>Who is about to be out of the team, if it is said twice.</summary>
    private string? _parting;
    private int _page;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => (IsOpen, _parting, _page) = (true, null, 0);

    public void Close() => IsOpen = false;

    /// <summary>Takes in who there is, and where the team lives.</summary>
    public void Know(IReadOnlyList<Person> company, Stronghold? home) => (_company, _home) = (company, home);

    private Person[] Team => [.. _company.Where(p => p.Bond is Bond.You or Bond.Teammate)];

    /// <summary>Everyone else, whoever is waiting for an answer first.</summary>
    private Person[] Others => [.. _company.Where(p => p.Bond is not (Bond.You or Bond.Teammate)).OrderByDescending(p => p.Bond == Bond.AskedYou)];

    private Person[] OnPage => [.. Others.Skip(_page * Shown).Take(Shown)];

    /// <summary>Whoever they would like in their team just now, and whoever is to leave it.</summary>
    public (string? TeamUp, string? PartWith) Step(Input input, View view)
    {
        var (team, others, mouse) = (Team, OnPage, view.PixelAt(input.Mouse));
        if (input.Tapped(Keys.D9) && Others.Length > Shown) _page = (_page + 1) % ((Others.Length + Shown - 1) / Shown);
        for (var n = 0; n < others.Length; n++)
            if (CanAsk(others[n], team) && (input.Tapped(Keys.D1 + n) || (input.LeftClicked && Place(view, n, isTeam: false).Contains(mouse)))) return (others[n].Name, null);
        if (team.Length < 2) return default;

        var leaving = input.Tapped(Keys.L) ? team.First(p => p.Bond == Bond.You).Name : null;
        if (input.LeftClicked) leaving = team.Where((p, n) => CanSendAway(p, team) && Place(view, n, isTeam: true).Contains(mouse)).Select(p => p.Name).FirstOrDefault();
        else if (leaving is null) return default;
        if (leaving is not null && leaving == _parting)
        {
            _parting = null;
            return (null, leaving);
        }
        _parting = leaving;
        return default;
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var (team, others, left) = (Team, OnPage, Left(view));
        var foot = First + Math.Max(3, Math.Max(team.Length, others.Length)) * Line + 7;
        var tall = foot - Top + (_home is { } land ? 54 + LegendTall(land) : Line + 6);
        pen.Box(left, Top, Wide, tall, Pen.Panel * 0.92f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);

        var isTeam = team.Length > 1;
        pen.Text(isTeam ? $"Your team, {team.Length} of {TeamBook.Most}" : "You are on your own", left + Edge, Top + 5, Pen.Lit);
        if (isTeam) pen.Text("L  leave", Place(view, 0, isTeam: true).Right - pen.Width("L  leave"), Top + 5, Pen.Quiet);
        for (var n = 0; n < team.Length; n++)
        {
            var (who, row) = (team[n], Place(view, n, isTeam: true));
            var canGo = CanSendAway(who, team);
            pen.Text(who.Name, row.X, row.Y, who.IsHere ? Pen.Ink : Pen.Quiet);
            var note = who.Name == _parting && canGo ? "click again: send away" : string.Join(", ", new[] { who.Bond == Bond.You ? "you" : "", isTeam && n == 0 ? "leads" : "", who.IsHere ? "" : "away" }.Where(w => w.Length > 0));
            pen.Text(note, row.X + pen.Width(who.Name) + 8, row.Y, who.Name == _parting && canGo ? Pen.Bad : Pen.Quiet);
            if (canGo && who.Name != _parting) pen.Text("send away", row.Right - pen.Width("send away"), row.Y, Pen.Quiet * 0.7f);
        }
        if (!isTeam)
        {
            pen.Text("A team shares its land: all of", left + Edge, First + Line, Pen.Quiet);
            pen.Text("you can build, dig and open there.", left + Edge, First + 2 * Line, Pen.Quiet);
        }

        var right = Place(view, 0, isTeam: false);
        pen.Text(Others.Length > Shown ? $"Others here, {Others.Length}      9  more" : "Others here", right.X, Top + 5, Pen.Lit);
        if (others.Length == 0)
        {
            pen.Text("Nobody just now. Anyone who joins", right.X, First, Pen.Quiet);
            pen.Text("this world will be listed.", right.X, First + Line, Pen.Quiet);
        }
        for (var n = 0; n < others.Length; n++)
        {
            var (who, row, can) = (others[n], Place(view, n, isTeam: false), CanAsk(others[n], team));
            if (who.Bond == Bond.AskedYou && can) pen.Box(row.X - 4, row.Y, row.Width + 4, row.Height - 1, Pen.Good * 0.14f);
            pen.Text($"{n + 1}  {who.Name}", row.X, row.Y, can ? Pen.Ink : Pen.Quiet);
            var note = who.Bond switch
            {
                Bond.AskedYou when can => "wants you: say yes",
                Bond.AskedByYou => "asked",
                _ when who.HasTeam && isTeam => "in another team",
                _ when !can => "your team is full",
                _ when who.HasTeam => "ask to join them",
                _ => "ask to team up",
            };
            pen.Text(note, row.Right - pen.Width(note), row.Y, who.Bond == Bond.AskedYou && can ? Pen.Good : can ? Pen.Lit : Pen.Quiet);
        }

        pen.Box(left + Edge, foot - 2, Wide - 2 * Edge, 1, Pen.Quiet * 0.25f);
        foot += 2;
        var isLeaving = isTeam && _parting == journey.Name;
        if (_home is { } home) DrawLand(home, left + Edge, foot, isLeaving);
        else if (!isLeaving) pen.Text(isTeam ? "Set your claim stones side by side, and they hold their land as one stronghold." : "Claim stones that a team sets side by side hold their land as one stronghold.", left + Edge, foot, Pen.Quiet);
        if (isLeaving) pen.Text("L again: leave. If your claim stone stands with theirs, you take it with you.", left + Edge, foot, Pen.Bad);
    }

    /// <summary>Four to a line.</summary>
    private static int LegendTall(Stronghold home) => 2 + 10 * ((home.Claims.Count + 3) / 4);

    /// <summary>The stones as they stand, and under them the land from end to end, each stone's share in its own color.</summary>
    private void DrawLand(Stronghold home, int x, int y, bool isLeaving)
    {
        const int wide = Wide - 2 * Edge;
        if (!isLeaving)
        {
            pen.Text($"{(home.Claims.Count == 1 ? "One claim stone holds" : $"{home.Claims.Count} claim stones hold")} {home.Wide} squares", x, y, Pen.Ink);
            var combination = DialWords.Of(home.Dimension);
            pen.Text(combination, x + wide - pen.Width(combination), y, Pen.Quiet);
        }
        y += Line + 4;

        var (west, all) = (home.Claims.Sum(c => c.West), (float)home.Wide);
        var across = home.Wide - home.Claims.Sum(c => c.West + c.East);
        int At(float column) => x + (int)MathF.Round(column / all * wide);
        pen.Box(x - 1, y + 16, wide + 2, BarTall + 2, Color.Black * 0.6f);
        pen.Box(At(west), y + 17, Math.Max(1, At(west + across) - At(west)), BarTall, Pen.Ink);
        var (toWest, toEast) = ((float)west, (float)west + across);
        for (var n = 0; n < home.Claims.Count; n++)
        {
            var (claim, ink) = (home.Claims[n], Inks[n % Inks.Length]);
            Fill(toWest - claim.West, toWest, ink);
            Fill(toEast, toEast + claim.East, ink);
            (toWest, toEast) = (toWest - claim.West, toEast + claim.East);
        }

        // Each stone where it stands beside the others, over the middle of what they hold.
        var (top, low) = (home.Claims.Min(c => c.Row), home.Claims.Max(c => c.Row));
        var size = Math.Clamp(15 / (low - top + 1), 2, 6);
        var start = Land.Around(home.First + west);
        for (var n = 0; n < home.Claims.Count; n++)
            pen.Box(At(west + across / 2f) - across * (size + 1) / 2 + Land.Around(home.Claims[n].X - start) * (size + 1), y + 15 - (low - home.Claims[n].Row + 1) * (size + 1), size, size, Inks[n % Inks.Length]);

        y += 17 + BarTall + 4;
        for (var n = 0; n < home.Claims.Count; n++)
            pen.Text($"{home.Claims[n].Holder} {Words.Share(home.Claims[n])}", x + n % 4 * (wide / 4), y + n / 4 * 10, Inks[n % Inks.Length], Pen.Small);

        void Fill(float from, float to, Color ink)
        {
            var (a, b) = (At(from), At(to));
            if (b <= a) return;
            pen.Box(a, y + 17, b - a, BarTall, ink * 0.8f);
            pen.Box(a, y + 17, 1, BarTall, Color.Black * 0.35f);
        }
    }

    private static bool CanAsk(Person who, Person[] team) => who.Bond is Bond.Stranger or Bond.AskedYou && team.Length < TeamBook.Most && !(who.HasTeam && team.Length > 1);

    /// <summary>Whoever leads a team is the first in it, and may send away anyone but themselves.</summary>
    private static bool CanSendAway(Person who, Person[] team) => team.Length > 1 && team[0].Bond == Bond.You && who.Bond == Bond.Teammate;

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle Place(View view, int n, bool isTeam) => new(Left(view) + (isTeam ? Edge : Wide - Edge - Half), First + n * Line, Half, Line);
}

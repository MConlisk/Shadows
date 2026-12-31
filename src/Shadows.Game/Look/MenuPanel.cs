using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Everything the menu leads to, from the top down. Some of it is to be read in the menu itself.</summary>
internal enum MenuRow : byte { Back, Jobs, Messages, Pack, Making, You, Team, Cards, World, Keys, Screen, Leave }

/// <summary>What there is to read in the menu, apart from what the journey itself knows.</summary>
internal sealed record Reading
{
    public required QuestLog Quests { get; init; }
    /// <summary>All that has been said and told, the latest last.</summary>
    public required IReadOnlyList<(string Who, string Words)> Log { get; init; }
    /// <summary>About the world they are in, a paragraph at a time.</summary>
    public required IReadOnlyList<(string Head, string Words)> World { get; init; }
    public required Shows Shows { get; init; }
    /// <summary>Who is waiting to hear whether they would like to be in a team.</summary>
    public string? Waiting { get; init; }
}

/// <summary>
/// The way to everything there is to read or to set, so that none of it has to be on the screen. The rows are down the left,
/// and what the one that is chosen has to say is beside them.
/// </summary>
internal sealed class MenuPanel(Pen pen) : IPanel
{
    private const int Wide = 580, Tall = 284, Edge = 14, Line = 15, RowTall = 21, Side = 132, Top = 34;

    private static readonly IReadOnlyList<MenuRow> Rows = Enum.GetValues<MenuRow>();

    private static readonly (string Keys, string Does)[] KeyList =
    [
        ("A D", "walk"), ("Space", "jump"), ("Shift", "run"), ("W S", "ladder"), (Pen.LeftButton, "dig, strike"), (Pen.RightButton, "build, open, press"), ("1 2 3", "what is in your hand"),
        ("Shift Ctrl Alt", "with 1 to 0: more belt"), ("X", "weapon"), ("C", "claim stone"), ("Q E", "have something in mind"), ("R", "hold on to it as you walk"), ("N", "make a card of this place"),
        ("F", "cards"), ("I", "pack"), ("T", "make things"), ("K", "you"), ("P", "team"), ("J", "jobs"), ("M", "messages"), ("V", "talk, open, press"), ("Z", "pick things up"), ("B", "mend"), ("Enter", "say something"), ("F11", "full screen"), ("Esc", "back"),
    ];

    private Reading? _reading;
    private MenuRow _at;
    private int _option, _up;
    /// <summary>The arrow keys go up and down what is beside the rows, and not the rows themselves.</summary>
    private bool _isBeside;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => Open(MenuRow.Back);

    public void Open(MenuRow at) => (IsOpen, _at, _up, _isBeside) = (true, at, 0, false);

    public void Close() => IsOpen = false;

    /// <summary>Whether it is open at one of its rows.</summary>
    public bool IsAt(MenuRow row) => IsOpen && _at == row;

    public void Know(Reading reading) => _reading = reading;

    /// <summary>The row they pressed that leads somewhere else, or what they would like to have on their screen from now on.</summary>
    public (MenuRow? Go, Shows? Shows) Step(Input input, Glass glass)
    {
        if (_reading is not { } reading) return default;
        var mouse = glass.PixelAt(input.Mouse);
        var row = Rows.Where(r => RowPlace(glass, r).Contains(mouse)).Cast<MenuRow?>().FirstOrDefault();
        var option = _at == MenuRow.Screen ? Enumerable.Range(0, Shows.All.Count).Where(n => OptionPlace(glass, n).Contains(mouse)).Cast<int?>().FirstOrDefault() : null;
        if (input.MouseMoved || input.LeftClicked)
        {
            if (row is { } over) At(over);
            if (option is { } one) (_option, _isBeside) = (one, true);
        }
        if (input.LeftClicked)
        {
            if (option is { } which) return (null, reading.Shows.Turn(Shows.All[which]));
            return row is { } pressed && LeadsAway(pressed) ? (pressed, null) : default;
        }
        _up = Math.Max(0, _up + (_at == MenuRow.Messages ? 3 * input.Wheel : 0));

        var (across, down) = Grid.Arrows(input);
        if (_isBeside)
        {
            _option = (_option + down + Shows.All.Count) % Shows.All.Count;
            if (across < 0) _isBeside = false;
            return input.Tapped(Keys.Enter) ? (null, reading.Shows.Turn(Shows.All[_option])) : default;
        }
        if (down != 0) At((MenuRow)(((int)_at + down + Rows.Count) % Rows.Count));
        if (_at == MenuRow.Screen && (across > 0 || input.Tapped(Keys.Enter))) _isBeside = true;
        else if (LeadsAway(_at) && input.Tapped(Keys.Enter)) return (_at, null);
        return default;

        void At(MenuRow next)
        {
            if (next != _at) (_at, _up) = (next, 0);
            _isBeside = false;
        }
    }

    public void Draw(Journey journey, Glass glass, in Palette p)
    {
        if (_reading is not { } reading) return;
        var left = Left(glass);
        pen.Box(0, 0, glass.Size.X, glass.Size.Y, Pen.Panel * 0.4f);
        pen.Board(new Rectangle(left, Top, Side, Tall));
        foreach (var row in Rows)
        {
            var (place, isAt) = (RowPlace(glass, row), row == _at);
            if (isAt) pen.Plate(place, "gold", new Color(150, 130, 120) * (_isBeside ? 0.5f : 1));
            pen.Text(NameOf(row), place.X + 8, place.Y + 2, isAt ? Color.White : IsNews(row, journey, reading) ? Pen.Good : Pen.Ink);
            if (KeyOf(row) is { } key) pen.Key(key, place.Right - 6 - pen.HintWidth(key, "") + 5, place.Y + 3, 0.85f);
        }
        if (LeadsAway(_at)) return;
        pen.Board(new Rectangle(left + Side + 4, Top, Wide - Side - 4, Tall));
        var (x, y, wide) = (left + Side + 4 + Edge, Top + 10, Wide - Side - 4 - 2 * Edge);
        switch (_at)
        {
            case MenuRow.Jobs: DrawJobs(journey, reading.Quests, x, y, wide); break;
            case MenuRow.Messages: DrawLog(reading.Log, x, y, wide); break;
            case MenuRow.World: DrawWorld(reading.World, x, y, wide); break;
            case MenuRow.Keys: DrawKeys(x, y); break;
            default: DrawOptions(glass, reading.Shows, x, y); break;
        }
    }

    private static string NameOf(MenuRow row) => row switch
    {
        MenuRow.Making => "Make",
        MenuRow.Leave => "Leave",
        _ => row.ToString(),
    };

    private static string? KeyOf(MenuRow row) => row switch
    {
        MenuRow.Back => "Esc", MenuRow.Jobs => "J", MenuRow.Messages => "M", MenuRow.Pack => "I", MenuRow.Making => "T",
        MenuRow.You => "K", MenuRow.Team => "P", MenuRow.Cards => "F", MenuRow.Keys => "H", _ => null,
    };

    private static bool LeadsAway(MenuRow row) => row is MenuRow.Back or MenuRow.Pack or MenuRow.Making or MenuRow.You or MenuRow.Team or MenuRow.Cards or MenuRow.Leave;

    /// <summary>There is something to be decided there, or to be had.</summary>
    private static bool IsNews(MenuRow row, Journey journey, Reading reading) => row switch
    {
        MenuRow.You => journey.Character.Class == CharacterClass.None || Character.Attributes.Any(journey.Character.CanRaise),
        MenuRow.Team => reading.Waiting is not null,
        MenuRow.Jobs => reading.Quests.Taken.Any(t => IsDone(t, journey)),
        MenuRow.Cards => journey.Pack.Counts.Any(i => i.Key.AsSealed is not null),
        _ => false,
    };

    private static bool IsDone((Quest Quest, int Slain) taken, Journey journey) => QuestLog.Progress(taken.Quest, taken.Slain, journey.Pack) >= taken.Quest.Count;

    private void DrawJobs(Journey journey, QuestLog quests, int x, int y, int wide)
    {
        if (quests.Taken.Count == 0) y = Paragraph("None. Marrow and Tansy have some, in the town. Each makes your land wider.", x, y, wide, Pen.Ink);
        foreach (var taken in quests.Taken)
        {
            var (quest, done) = (taken.Quest, IsDone(taken, journey));
            var far = done ? $"tell {(quest.Beast is null ? "Tansy" : "Marrow")}" : $"{QuestLog.Progress(quest, taken.Slain, journey.Pack)} of {quest.Count}";
            pen.Text(Words.Of(quest), x, y, done ? Pen.Good : Pen.Lit);
            pen.Text(far, x + wide - pen.Width(far), y, done ? Pen.Good : Pen.Ink);
            y = Paragraph(Words.Where(quest), x + 10, y + Line, wide - 10, Pen.Quiet);
            pen.Text(Words.Reward(quest), x + 10, y, Pen.Quiet);
            y += Line + 8;
        }
        pen.Text($"Done: {quests.Finished}", x, Top + Tall - 26, Pen.Quiet);
    }

    private void DrawLog(IReadOnlyList<(string Who, string Words)> log, int x, int y, int wide)
    {
        if (log.Count == 0) pen.Text("Nothing has happened yet.", x, y, Pen.Quiet);
        const int shown = (Tall - 24) / (Line - 1);
        // Only as far back as it takes to fill what is on show, and what has been gone past.
        var lines = new List<(string Words, bool IsSaid, bool IsFirst)>();
        for (var n = log.Count - 1; n >= 0 && lines.Count < shown + _up; n--)
        {
            var isSaid = log[n].Who.Length > 0;
            var wrapped = pen.Wrap(isSaid ? $"{log[n].Who}: {log[n].Words}" : log[n].Words, wide - 14).ToArray();
            for (var l = wrapped.Length - 1; l >= 0; l--) lines.Add((wrapped[l], isSaid, l == 0));
        }
        _up = Math.Clamp(_up, 0, Math.Max(0, lines.Count - shown));
        var seen = lines.Skip(_up).Take(shown).Reverse().ToArray();
        for (var n = 0; n < seen.Length; n++)
        {
            if (seen[n].IsFirst) pen.Box(x, y + n * (Line - 1) + 7, 3, 2, Pen.Quiet * 0.7f);
            pen.Text(seen[n].Words, x + 10, y + n * (Line - 1), seen[n].IsSaid ? Pen.Lit : Pen.Ink);
        }
    }

    private void DrawWorld(IReadOnlyList<(string Head, string Words)> world, int x, int y, int wide)
    {
        foreach (var (head, words) in world)
        {
            pen.Text(head, x, y, Pen.Lit);
            y = Paragraph(words, x + 78, y, wide - 78, Pen.Ink) + 5;
        }
    }

    private void DrawKeys(int x, int y)
    {
        const int step = 20;
        var half = (KeyList.Length + 1) / 2;
        for (var n = 0; n < KeyList.Length; n++) pen.Hint(KeyList[n].Keys, KeyList[n].Does, x + n / half * 226, y + n % half * step, Pen.Ink);
    }

    private void DrawOptions(Glass glass, Shows shows, int x, int y)
    {
        for (var n = 0; n < Shows.All.Count; n++)
        {
            var (place, isOn) = (OptionPlace(glass, n), shows[Shows.All[n]]);
            if (_isBeside && n == _option) pen.Box(place.X, place.Y, place.Width, place.Height, Pen.Lit * 0.15f);
            pen.Plate(new Rectangle(place.X + 4, place.Y + 2, 14, 14), isOn ? "green" : "brown", isOn ? Color.White : new Color(120, 116, 116));
            pen.Text(Shows.NameOf(Shows.All[n]), place.X + 26, place.Y + 1, isOn ? Pen.Ink : Pen.Quiet);
        }
    }

    /// <summary>Returns where the next would go.</summary>
    private int Paragraph(string words, int x, int y, int wide, Color ink)
    {
        foreach (var line in pen.Wrap(words, wide))
        {
            pen.Text(line, x, y, ink);
            y += Line;
        }
        return y;
    }

    private static int Left(Glass glass) => (glass.Size.X - Wide) / 2;

    private static Rectangle RowPlace(Glass glass, MenuRow row) => new(Left(glass) + 6, Top + 10 + (int)row * RowTall + (row == MenuRow.Leave ? 10 : 0), Side - 12, RowTall - 1);

    private static Rectangle OptionPlace(Glass glass, int n) => new(Left(glass) + Side + Edge, Top + 10 + n * 19, Wide - Side - 2 * Edge, 19);
}

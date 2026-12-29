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
    private const int Wide = 580, Tall = 282, Edge = 12, Line = 15, RowTall = 20, Side = 156, Top = 38;

    private static readonly IReadOnlyList<MenuRow> Rows = Enum.GetValues<MenuRow>();

    private static readonly (string Keys, string Does)[] KeyList =
    [
        ("A D", "walk"), ("Space", "jump"), ("Shift", "run"), ("W S", "up and down a ladder"), ("Q E", "have something in mind"), ("R", "hold on to it as you walk"),
        ("N", "make a card of this place"), ("F", "your cards"), ("Left click", "dig, or strike"), ("Right click", "build, open or press"), ("1 to 0", "what is in your hand"), ("Enter", "say something"),
        ("X", "your weapon"), ("C", "your claim stone"), ("T", "make things"), ("I", "what you carry"), ("K", "you"), ("P", "your team"),
        ("J", "your jobs"), ("M", "what was said"), ("V", "talk, open or press"), ("Z", "pick things up"), ("B", "mend what you built"), ("H", "these keys"), ("F11", "full screen"), ("Esc", "back, or the menu"),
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
    public (MenuRow? Go, Shows? Shows) Step(Input input, View view)
    {
        if (_reading is not { } reading) return default;
        var mouse = view.PixelAt(input.Mouse);
        var row = Rows.Where(r => RowPlace(view, r).Contains(mouse)).Cast<MenuRow?>().FirstOrDefault();
        var option = _at == MenuRow.Screen ? Enumerable.Range(0, Shows.All.Count).Where(n => OptionPlace(view, n).Contains(mouse)).Cast<int?>().FirstOrDefault() : null;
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

    public void Draw(Journey journey, View view, in Palette p)
    {
        if (_reading is not { } reading) return;
        var left = Left(view);
        pen.Box(0, 0, view.Size.X, view.Size.Y, Pen.Panel * 0.45f);
        pen.Box(left, Top, Wide, Tall, Pen.Panel * 0.94f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Box(left + Side, Top + 10, 1, Tall - 20, Pen.Quiet * 0.25f);
        foreach (var row in Rows)
        {
            var (place, isAt) = (RowPlace(view, row), row == _at);
            if (isAt) pen.Box(place.X, place.Y, place.Width, place.Height, Pen.Lit * (_isBeside ? 0.07f : 0.15f));
            pen.Text(NameOf(row), place.X + 8, place.Y + 2, isAt ? Pen.Lit : IsNews(row, journey, reading) ? Pen.Good : Pen.Ink);
            if (KeyOf(row) is { } key) pen.Text(key, place.Right - 8 - pen.Width(key), place.Y + 2, Pen.Quiet * 0.8f);
        }
        var (x, y, wide) = (left + Side + Edge + 4, Top + 10, Wide - Side - 2 * Edge - 8);
        switch (_at)
        {
            case MenuRow.Jobs: DrawJobs(journey, reading.Quests, x, y, wide); break;
            case MenuRow.Messages: DrawLog(reading.Log, x, y, wide); break;
            case MenuRow.World: DrawWorld(reading.World, x, y, wide); break;
            case MenuRow.Keys: DrawKeys(x, y); break;
            case MenuRow.Screen: DrawOptions(view, reading.Shows, x, y); break;
            default: foreach (var words in About(_at, journey, reading)) y = Paragraph(words, x, y, wide, Pen.Ink) + 4; break;
        }
    }

    private static string NameOf(MenuRow row) => row switch
    {
        MenuRow.Back => "Back to the game",
        MenuRow.Pack => "What you carry",
        MenuRow.Making => "Make things",
        MenuRow.World => "This world",
        MenuRow.Screen => "On the screen",
        MenuRow.Leave => "Save and leave",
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

    /// <summary>What a row that leads somewhere has to say before anybody goes there.</summary>
    private static IEnumerable<string> About(MenuRow row, Journey journey, Reading reading)
    {
        var you = journey.Character;
        switch (row)
        {
            case MenuRow.Back:
                yield return "The world goes on while this is open.";
                yield return "Everything there is to read is in here, and nothing of it has to be on your screen. What is there is for you to choose, under On the screen.";
                break;
            case MenuRow.Pack: yield return $"You carry {Words.Load(journey.Pack.Weight, you.Carries)}."; break;
            case MenuRow.Making: yield return "Everything you can make, with your hands or at a bench that is near you, and what it takes."; break;
            case MenuRow.You:
                yield return you.Class == CharacterClass.None ? "You haven't said yet what you are." : $"You are a {Words.Of(you.Class)}, level {you.Level}, with {you.Experience} experience.";
                if (you.Class != CharacterClass.None) yield return you.Unspent > 0 ? $"You have {Words.Count(you.Unspent, "point")} to spend." : $"{Words.ToCome(you)}.";
                break;
            case MenuRow.Team:
                var others = journey.Team.Where(name => name != journey.Name).ToArray();
                yield return others.Length == 0 ? "You are on your own." : $"You are in a team with {string.Join(" and ", others)}.";
                if (reading.Waiting is { } who) yield return $"{who} would like to team up with you.";
                break;
            case MenuRow.Cards:
                yield return $"You have {Words.Count(journey.Deck.All.Count, "card")}, and can have {Deck.Most}.";
                if (journey.Pack.Counts.Where(i => i.Key.AsSealed is not null).Sum(i => i.Value) is > 0 and var sealedOnes) yield return $"You carry {Words.Count(sealedOnes, "sealed card")} too.";
                break;
            case MenuRow.Leave: yield return "Back to the title. Everything is saved, here and wherever the world is."; break;
        }
    }

    private static bool IsDone((Quest Quest, int Slain) taken, Journey journey) => QuestLog.Progress(taken.Quest, taken.Slain, journey.Pack) >= taken.Quest.Count;

    private void DrawJobs(Journey journey, QuestLog quests, int x, int y, int wide)
    {
        if (quests.Taken.Count == 0) y = Paragraph("You have none. In the town, Marrow has beasts for you to hunt and Tansy has things for you to bring. Each job you do makes your land wider.", x, y, wide, Pen.Ink);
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
        pen.Text($"Jobs done: {quests.Finished}", x, Top + Tall - 26, Pen.Quiet);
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
        const int step = Line + 4;
        var half = (KeyList.Length + 1) / 2;
        for (var n = 0; n < KeyList.Length; n++)
        {
            var (left, top) = (x + n / half * 238, y + n % half * step);
            pen.Text(KeyList[n].Keys, left, top, Pen.Lit);
            pen.Text(KeyList[n].Does, left + (n < half ? 74 : 34), top, Pen.Ink);
        }
        pen.Text("Hold Shift, Ctrl or Alt with 1 to 0 for the rest of your belt.", x, y + half * step, Pen.Quiet);
    }

    private void DrawOptions(View view, Shows shows, int x, int y)
    {
        for (var n = 0; n < Shows.All.Count; n++)
        {
            var (place, isOn) = (OptionPlace(view, n), shows[Shows.All[n]]);
            if (_isBeside && n == _option) pen.Box(place.X, place.Y, place.Width, place.Height, Pen.Lit * 0.15f);
            pen.Box(place.X + 4, place.Y + 3, 11, 11, Pen.Quiet);
            pen.Box(place.X + 5, place.Y + 4, 9, 9, Pen.Panel);
            if (isOn) pen.Box(place.X + 7, place.Y + 6, 5, 5, Pen.Good);
            pen.Text(Shows.NameOf(Shows.All[n]), place.X + 22, place.Y, isOn ? Pen.Ink : Pen.Quiet);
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

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle RowPlace(View view, MenuRow row) => new(Left(view) + 6, Top + 10 + (int)row * RowTall + (row == MenuRow.Leave ? 22 : 0), Side - 12, RowTall);

    private static Rectangle OptionPlace(View view, int n) => new(Left(view) + Side + Edge, Top + 8 + n * 17, Wide - Side - 2 * Edge, 17);
}

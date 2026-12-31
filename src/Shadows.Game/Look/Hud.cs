using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>A conversation with a villager.</summary>
internal sealed record Conversation(Villager With, string Words, IReadOnlyList<Quest> Offers);

/// <summary>What the overlay needs to know that the journey itself doesn't.</summary>
internal sealed record HudState
{
    /// <summary>What there is to be on the screen. Everything else is in the menu.</summary>
    public required Shows Shows { get; init; }
    public required Belt Belt { get; init; }
    /// <summary>Which row of it is in reach.</summary>
    public required int Row { get; init; }
    public required Grip Held { get; init; }
    /// <summary>Which place in that row is in hand, if any of them is.</summary>
    public int? Place { get; init; }
    public Mode Mode { get; init; }
    /// <summary>What a key has opened over the land, if anything has been.</summary>
    public IPanel? Panel { get; init; }
    /// <summary>What is in the open chest, if one is.</summary>
    public ChestPanel? Chest { get; init; }
    public required QuestLog Quests { get; init; }
    /// <summary>What they have in mind, and how plainly that is to be seen just now.</summary>
    public (Dial What, float Share) Mind { get; init; }
    /// <summary>Where on the glass the top of their head is.</summary>
    public Vector2 Over { get; init; }
    /// <summary>The card held up.</summary>
    public Card? Card { get; init; }
    /// <summary>They are where that would take them.</summary>
    public bool HasArrived { get; init; }
    /// <summary>A picture on its way from a part of the screen into the deck, and how far on its way it is.</summary>
    public (Texture2D Picture, Rectangle From, float Share)? Flying { get; init; }
    /// <summary>The heart of the darkness, if it is near.</summary>
    public Heart? Heart { get; init; }
    public Conversation? Talk { get; init; }
    public IReadOnlyList<(string Who, string Words, float Fade)> Said { get; init; } = [];
    /// <summary>What you are in the middle of typing, if you are.</summary>
    public string? Draft { get; init; }
    /// <summary>What just happened, and how plainly it still shows.</summary>
    public (string Words, float Fade)? Message { get; init; }
    /// <summary>What just came into their hands, the latest last.</summary>
    public IReadOnlyList<(Item What, int Count, float Fade)> Gains { get; init; } = [];
    /// <summary>What somebody new has still to do for the first time, and with which keys.</summary>
    public IReadOnlyList<(string Keys, string Does)> Lessons { get; init; } = [];
    /// <summary>Someone who would like to be in a team with you, and is waiting to hear.</summary>
    public string? Waiting { get; init; }
    /// <summary>They are where they can mend something of theirs, and there is something to mend.</summary>
    public bool CanMend { get; init; }
    public string? FelledBy { get; init; }
    /// <summary>Where they are, and whose land it is.</summary>
    public string Where { get; init; } = "";
    public string Speed { get; init; } = "";
}

/// <summary>
/// What is on the screen over the world. That is as little as can be: the belt, health while there is something wrong with
/// it, and a line about whatever just happened, which goes again. Each of them, and anything else, can be had or not
/// (<see cref="Shows"/>), and all there is to read is in the menu.
/// </summary>
internal sealed class Hud(SpriteBatch batch, Sheet sheet, Pen pen, Cards cards, People people)
{
    private const int Line = 16;
    /// <summary>As much of somebody as is seen of them in a talk.</summary>
    private static readonly Rectangle Bust = new(28, 12, 23, 24);
    private static readonly Color Corrupt = new(186, 118, 255);

    /// <summary>The card last held up, and how far up it is.</summary>
    private Card? _card;
    private float _raised;
    /// <summary>How plainly their health shows.</summary>
    private float _unwell;

    /// <param name="p">Earth and rock on the belt look like those underfoot.</param>
    public void Draw(Journey journey, Glass glass, HudState s, in Palette p, double dt)
    {
        glass.Begin();
        // Nothing else is worth a look behind either of these.
        if (s.Panel is { } whole and ({ IsWhole: true } or MenuPanel))
        {
            whole.Draw(journey, glass, p);
            batch.End();
            return;
        }
        if (journey.Fallen > 0) DrawFallen(journey, glass, s);
        DrawMind(journey, s);
        DrawCard(glass, s, dt);
        if (s.Shows[Shown.Heart]) DrawHeart(journey, glass, s);
        DrawSelf(journey, glass, s, dt);
        if (s.Shows[Shown.Belt]) DrawBelt(journey, glass, s, p);
        var isClear = s.Panel is null && s.Chest is null && s.Talk is null;
        if (s.Shows[Shown.Reminders] && isClear) DrawReminders(journey, glass, s);
        // A panel and a chest stand where people's words would be.
        if (isClear || s.Draft is not null) DrawSaid(glass, s);
        if (s.Shows[Shown.Messages] && s.Message is var (words, fade))
        {
            // Between the globe, and as much on the other side.
            var lines = pen.Wrap(words, glass.Size.X - 200).ToArray();
            for (var n = 0; n < lines.Length; n++) pen.Centred(lines[n], glass.Size.X / 2, glass.Size.Y - (s.Shows[Shown.Held] ? 56 : 48) - (lines.Length - 1 - n) * Line, Pen.Ink * fade);
        }
        else if (isClear && s.Lessons.Count > 0) pen.Hints(s.Lessons, glass.Size.X / 2, glass.Size.Y - (s.Shows[Shown.Held] ? 58 : 48), Pen.Ink);
        DrawGains(glass, s, p);
        var top = 4;
        if (s.Shows[Shown.Speed]) top = Head(s.Speed, top);
        if (s.Shows[Shown.Place]) top = Head(s.Where, top);
        if (s.Shows[Shown.Jobs]) DrawJobs(journey, s, top + 2);
        if (s.Chest is { } panel && journey.Opened is { } chest) panel.Draw(journey, glass, chest, s.Mode, p);
        else if (s.Panel is { } open) open.Draw(journey, glass, p);
        else if (s.Talk is { } talk) DrawTalk(journey, glass, talk, s.Quests, p);
        if (s.Flying is var (picture, from, share)) DrawFlying(glass, picture, from, share);
        batch.End();
    }

    /// <summary>What came into their hands goes up the side, a picture and a number for each.</summary>
    private void DrawGains(Glass glass, HudState s, in Palette p)
    {
        for (var n = 0; n < s.Gains.Count; n++)
        {
            var (what, count, fade) = s.Gains[s.Gains.Count - 1 - n];
            var (words, y) = ($"+{count}", glass.Size.Y - 26 - n * 20);
            var x = glass.Size.X - 12 - Icons.Size - pen.Width(words);
            Icons.Draw(batch, sheet, what, x, y, p, fade);
            pen.Text(words, x + Icons.Size + 4, y, Pen.Ink * fade);
        }
    }

    /// <summary>A line in the corner at the top. Returns where the next one goes.</summary>
    private int Head(string words, int top)
    {
        pen.Text(words, 6, top, Pen.Ink);
        return top + Line;
    }

    /// <summary>A small picture over their head of what they have in mind. What it does is for them to find out.</summary>
    private void DrawMind(Journey journey, HudState s)
    {
        if (!s.Shows[Shown.Mind] || s.Mind.Share <= 0 || journey.Fallen > 0) return;
        var (x, y) = ((int)s.Over.X, (int)s.Over.Y - 24);
        const int wide = Sheet.SignSize + 8;
        batch.Draw(sheet.Texture, new Rectangle(x - wide / 2, y - 4, wide, wide), Sheet.Disc, Pen.Panel * (0.62f * s.Mind.Share));
        batch.Draw(sheet.Texture, new Vector2(x - Sheet.SignSize / 2, y), Sheet.Sign(s.Mind.What), Pen.Lit * s.Mind.Share);
    }

    /// <summary>How they are, in a globe down in the corner. The bars beside it are what they have learned and how much they carry.</summary>
    private void DrawSelf(Journey journey, Glass glass, HudState s, double dt)
    {
        var (you, share) = (journey.Character, journey.Health / journey.Character.FullHealth);
        _unwell += ((s.Shows[Shown.Health] || share < 0.995 ? 1 : 0) - _unwell) * (float)(1 - Math.Exp(-dt * (share < 0.995 ? 12 : 1.6)));
        if (_unwell <= 0.02f) return;
        var (at, ink, inside) = (new Vector2(5, glass.Size.Y - 67), Color.White * _unwell, new Color(26, 14, 24) * (0.85f * _unwell));
        batch.Draw(sheet.Texture, new Rectangle((int)at.X + 3, (int)at.Y + 3, 58, 58), Sheet.Disc, inside);
        pen.Box((int)at.X + 63, (int)at.Y + 47, 49, 13, inside);
        pen.Share("globe/health", at + new Vector2(4, 4), share, isUpright: true, ink);
        var (from, to) = (Character.ExperienceFor(you.Level), Character.ExperienceFor(you.Level + 1));
        pen.Share("globe/upper", at + new Vector2(66, 47), you.Level == Character.TopLevel ? 1 : (you.Experience - from) / (double)(to - from), isUpright: false, ink);
        // It turns from blue to red as there gets to be no room for any more.
        var load = (double)journey.Pack.Weight / you.Carries;
        pen.Share("globe/lower", at + new Vector2(63, 54), load, isUpright: false, load < 0.95 ? ink : new Color(255, 130, 110) * _unwell);
        pen.Piece("globe", at, ink);
        pen.Centred($"{you.Level}", (int)at.X + 41, (int)at.Y + 52, Pen.Lit * _unwell, Pen.Small);
    }

    /// <summary>The card in hand, big enough to make out, in the corner. It is brought up and put down.</summary>
    private void DrawCard(Glass glass, HudState s, double dt)
    {
        _card = s.Card ?? _card;
        _raised += ((s.Card is null ? 0 : 1) - _raised) * (float)(1 - Math.Exp(-dt * 14));
        if (_card is not { } card || _raised < 0.02f) return;
        var where = Cards.HandOf(glass) + new Vector2(0, (1 - _raised) * 90);
        cards.Smoothly(() =>
        {
            if (s.HasArrived) cards.DrawHalo(where, Cards.InHand, 0.05f, Pen.Lit);
            cards.Draw(card, where, Cards.InHand, 0.05f, Color.White);
        });
    }

    /// <summary>What was on the screen is a card, and goes into the deck.</summary>
    private void DrawFlying(Glass glass, Texture2D picture, Rectangle from, float share)
    {
        // It holds still for a moment, to be looked at.
        var away = MathHelper.SmoothStep(0, 1, Math.Clamp((share - 0.3f) / 0.7f, 0, 1));
        var where = Vector2.Lerp(from.Center.ToVector2(), Cards.HandOf(glass) + new Vector2(0, 20 + 70 * Math.Max(0, away - 0.8f) * 5), away);
        cards.Smoothly(() => cards.Draw(picture, where, MathHelper.Lerp(from.Width / (float)Pictures.Wide * (1 - 0.12f * Math.Min(1, share / 0.15f)), Cards.InHand, away), 0.05f * away + 0.25f * MathF.Sin(away * MathF.PI), Color.White));
        if (share < 0.16f) pen.Box(0, 0, glass.Size.X, glass.Size.Y, Color.White * (0.6f * (1 - share / 0.16f)));
    }

    /// <summary>How much there is left of what everyone is trying to stop, for as long as it knows that somebody is there.</summary>
    private void DrawHeart(Journey journey, Glass glass, HudState s)
    {
        if (s.Heart is not { Mood: not Mood.Asleep } heart || Sight.Between(journey.Here, DimensionId.Bottom) <= 0) return;
        const int wide = 240;
        var (x, y) = ((glass.Size.X - wide) / 2, 10);
        pen.Box(x - 1, y - 1, wide + 2, 8, Corrupt * 0.5f);
        pen.Box(x, y, wide, 6, new Color(14, 4, 24));
        pen.Box(x, y, (int)Math.Ceiling(wide * heart.Health), 6, heart.Mood == Mood.Spent ? new Color(150, 255, 150) : new Color(56, 196, 78));
        pen.Box(x, y, (int)Math.Ceiling(wide * heart.Health), 1, Color.White * 0.4f);
        if (heart.Mood == Mood.Spent) pen.Centred("Strike it now!", glass.Size.X / 2, y + 7, Pen.Lit);
    }

    /// <summary>Where on the picture a place in the row in reach is.</summary>
    public static Rectangle BeltCell(Glass glass, int across) => Grid.Place((glass.Size.X - Belt.Across * Grid.Cell + 2) / 2, glass.Size.Y - Grid.Cell - 4, across, 0);

    /// <summary>The row in reach, which keys reach the others, and what is in hand if that is in none of them you can see.</summary>
    private void DrawBelt(Journey journey, Glass glass, HudState s, in Palette p)
    {
        var colours = p;
        var ((left, top), first) = (BeltCell(glass, 0).Location, s.Row * Belt.Across);
        for (var n = 0; n < Belt.Across; n++)
        {
            var place = BeltCell(glass, n);
            Grid.DrawCell(pen, place, first + n == s.Place ? Pen.Lit : null);
            var item = s.Belt[first + n];
            if (!item.IsNothing) DrawHeld(new Grip(item, false), place);
            // Where empty hands are, or would be if you reached for them.
            else if (first + n == (s.Held == Grip.Empty ? s.Place : Belt.UsualRow * Belt.Across)) DrawHeld(Grip.Empty, place);
            if (s.Shows[Shown.BeltKeys]) Grid.DrawKey(pen, place, n);
        }
        if (s.Shows[Shown.BeltKeys]) for (var row = 0; row < Belt.UsualRow; row++) pen.Text(Words.KeyFor(row), left + Belt.Across * Grid.Cell + 4, top - 2 + row * 7, row == s.Row ? Pen.Lit : Pen.Quiet, Pen.Small);
        if (s.Place is null)
        {
            var place = Grid.Place(left - Grid.Cell - 8, top, 0, 0);
            Grid.DrawCell(pen, place, Pen.Lit);
            if (s.Card is null) DrawHeld(s.Held, place);
            else Icons.DrawCard(pen, place);
        }
        if (s.Shows[Shown.Held]) pen.Centred(s.Card is not null ? "card" : s.Held.Item == Item.Cutter ? "wire" : !s.Held.Item.IsNothing ? Words.Of(s.Held.Item) : s.Held.Fights ? "fists" : "dig", glass.Size.X / 2, top - 10, Pen.Quiet, Pen.Small);

        void DrawHeld(Grip grip, Rectangle place)
        {
            if (grip.Item.IsNothing) Icons.DrawHand(batch, sheet, people.Wardrobe, journey, grip.Fights, place.X + 2, place.Y + 2, colours);
            else Icons.DrawKept(batch, sheet, pen, journey, grip.Item, place, colours);
        }
    }

    private void DrawJobs(Journey journey, HudState s, int top)
    {
        for (var n = 0; n < s.Quests.Taken.Count; n++)
        {
            var (quest, slain) = s.Quests.Taken[n];
            var done = QuestLog.Progress(quest, slain, journey.Pack);
            var line = done >= quest.Count ? $"{Words.Short(quest)}: tell {(quest.Beast is null ? "Tansy" : "Marrow")}" : $"{Words.Short(quest)} {done}/{quest.Count}";
            pen.Text(line, 6, top + n * 14, done >= quest.Count ? Pen.Good : Pen.Ink);
        }
    }

    /// <summary>Says so for as long as there is something to decide about yourself, or somebody to answer.</summary>
    private void DrawReminders(Journey journey, Glass glass, HudState s)
    {
        var (you, y) = (journey.Character, 6);
        if (s.Waiting is { } who) Say("P", $"{who} wants to team up", Pen.Good);
        if (s.CanMend) Say("B", "mend", Pen.Good);
        if (you.Class == CharacterClass.None) Say("K", "choose what you are", Pen.Lit);
        else if (Character.Attributes.Any(you.CanRaise)) Say("K", $"+{you.Unspent}", Pen.Lit);

        void Say(string key, string words, Color ink)
        {
            pen.Hint(key, words, glass.Size.X - 6 - pen.HintWidth(key, words), y, ink);
            y += Line + 2;
        }
    }

    private void DrawSaid(Glass glass, HudState s)
    {
        var y = glass.Size.Y - 92;
        if (s.Draft is { } draft)
        {
            // Long enough to run off the edge, it slides along to keep its end in sight.
            var shown = draft;
            while (pen.Width(shown) > 330) shown = shown[1..];
            pen.Plate(new Rectangle(4, y - 2, 350, 19), "brown", new Color(120, 110, 110));
            pen.Text($"{shown}_", 10, y, Pen.Lit);
        }
        y -= Line;
        // Somebody who means to answer has to see what was said.
        if (!s.Shows[Shown.Talk] && s.Draft is null) return;
        foreach (var (who, words, fade) in s.Said.Reverse())
            foreach (var line in pen.Wrap(who.Length == 0 ? words : $"{who}: {words}", 300).Reverse())
            {
                if (y < 120) return;
                pen.Text(line, 6, y, (who.Length == 0 ? Pen.Quiet : Pen.Ink) * fade);
                y -= 13;
            }
    }

    private void DrawFallen(Journey journey, Glass glass, HudState s)
    {
        pen.Box(0, 0, glass.Size.X, glass.Size.Y, new Color(40, 6, 14) * 0.55f);
        pen.Centred(s.FelledBy ?? "You have fallen.", glass.Size.X / 2, 132, Pen.Ink);
        pen.Centred($"{Math.Ceiling(journey.Fallen):0}", glass.Size.X / 2, 152, Pen.Quiet, 2 * Pen.Plain);
    }

    private void DrawTalk(Journey journey, Glass glass, Conversation talk, QuestLog quests, in Palette p)
    {
        const int wide = 440, offerTall = 34, face = 56;
        var words = pen.Wrap(talk.Words, wide - face - 34).ToArray();
        var head = Math.Max(face + 20, 34 + words.Length * Line);
        var given = talk.Offers.Count > 0 ? quests.Taken.Count : 0;
        var h = head + talk.Offers.Count * offerTall + given * (Line + 2) + 28;
        var (x, y) = ((glass.Size.X - wide) / 2, 56);
        pen.Board(new Rectangle(x, y, wide, h));
        DrawFace(pen, people, Cast.Of(talk.With.Trade), x + 10, y + 10);
        pen.Text(talk.With.Name, x + face + 22, y + 8, Pen.Lit);
        pen.Text(talk.With.Calling, x + face + 30 + pen.Width(talk.With.Name), y + 8, Pen.Quiet);
        for (var n = 0; n < words.Length; n++) pen.Text(words[n], x + face + 22, y + 26 + n * Line, Pen.Ink);
        y += head;
        for (var n = 0; n < talk.Offers.Count; n++, y += offerTall)
        {
            var offer = talk.Offers[n];
            var taken = quests.Taken.Any(t => t.Quest == offer);
            pen.Plate(new Rectangle(x + 8, y, wide - 16, offerTall - 3), "brown", taken ? new Color(110, 104, 104) : new Color(178, 170, 166));
            pen.Key($"{n + 1}", x + 14, y + 8, taken ? 0.5f : 1);
            pen.Text(Words.Of(offer), x + 34, y + 1, taken ? Pen.Quiet : Pen.Lit);
            pen.Text(Words.Where(offer), x + 34, y + 14, Pen.Quiet);
            if (taken) pen.Text("taken", x + wide - 16 - pen.Width("taken"), y + 1, Pen.Good);
            else DrawReward(offer, x + wide - 14, y + 2, p);
        }
        for (var n = 0; n < given; n++, y += Line + 2)
        {
            var (quest, slain) = quests.Taken[n];
            pen.Hint($"{n + 4}", $"give up: {Words.Of(quest)}, {QuestLog.Progress(quest, slain, journey.Pack)} so far", x + 14, y + 2, Pen.Quiet);
        }
        var foot = x + 14 + (talk.Offers.Count > 0 ? pen.Hint("V", "goodbye", x + 14, y + 6, Pen.Ink) : pen.Hint("V", "go on", x + 14, y + 6, Pen.Ink));
        if (talk.Offers.Count == 0) pen.Hint("Esc", "goodbye", foot + 14, y + 6, Pen.Ink);
    }

    /// <summary>What a job brings, in pictures, and up to a place on the right.</summary>
    private void DrawReward(Quest quest, int right, int y, in Palette p)
    {
        var xp = $"{quest.Experience} xp";
        pen.Text(xp, right -= pen.Width(xp), y, Pen.Good);
        foreach (var (item, count) in new[] { ((Item)Tile.Lamp, quest.Lamps), (Tile.ClaimStone, quest.Land) })
        {
            var words = $"+{count}";
            pen.Text(words, right -= pen.Width(words) + 10, y, Pen.Good);
            Icons.Draw(batch, sheet, item, right -= Icons.Size + 3, y, p);
        }
    }

    /// <summary>Somebody's face in a frame, for whoever is talking to them.</summary>
    public static void DrawFace(Pen pen, People people, in Guise who, int x, int y)
    {
        pen.Cell(new Rectangle(x, y, 2 * Bust.Width + 8, 2 * Bust.Height + 8), new Color(150, 160, 190));
        people.DrawPart(who, Bust, new Vector2(x + 4, y + 4), Color.White, 2);
    }
}

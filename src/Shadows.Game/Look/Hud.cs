using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Somewhere the lock is showing the way to.</summary>
internal sealed record Goal(string Name, DimensionId Dimension, int X);

/// <summary>A conversation with a villager.</summary>
internal sealed record Conversation(Villager With, string Words, IReadOnlyList<Quest> Offers);

/// <summary>What the overlay needs to know that the journey itself doesn't.</summary>
internal sealed record HudState
{
    public required Dial Dial { get; init; }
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
    /// <summary>The chosen dial is being held, so it turns as they walk.</summary>
    public bool IsTurning { get; init; }
    public required Lands Lands { get; init; }
    public Goal? Goal { get; init; }
    /// <summary>The card held up, which is where the goal is then.</summary>
    public Card? Card { get; init; }
    /// <summary>A picture on its way from a part of the screen into the deck, and how far on its way it is.</summary>
    public (Texture2D Picture, Rectangle From, float Share)? Flying { get; init; }
    /// <summary>The heart of the darkness, if it is near.</summary>
    public Heart? Heart { get; init; }
    public Conversation? Talk { get; init; }
    public IReadOnlyList<(string Who, string Words, float Fade)> Said { get; init; } = [];
    /// <summary>What you are in the middle of typing, if you are.</summary>
    public string? Draft { get; init; }
    public string? Message { get; init; }
    /// <summary>Someone who would like to be in a team with you, and is waiting to hear.</summary>
    public string? Waiting { get; init; }
    public string? FelledBy { get; init; }
    public string? Speed { get; init; }
    public bool Help { get; init; }
}

/// <summary>The lock along the top, the belt along the bottom, and words when there is something to say.</summary>
internal sealed class Hud(SpriteBatch batch, Sheet sheet, Pen pen, Cards cards)
{
    private const int DialWide = 40, Line = 16;
    private static readonly Color Corrupt = new(186, 118, 255);

    private readonly double[] _rolls = new double[DimensionId.Dials];
    private bool _rolled;
    /// <summary>The card last held up, and how far up it is.</summary>
    private Card? _card;
    private float _raised;

    public void Draw(Journey journey, View view, HudState s, Func<DimensionId, Palette> paletteOf, double dt)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        if (s.Panel is { IsWhole: true } whole)
        {
            whole.Draw(journey, view, paletteOf(journey.Here));
            batch.End();
            return;
        }
        if (journey.Fallen > 0) DrawFallen(journey, view, s);
        DrawLock(journey, view, s, dt);
        DrawPlace(journey, view, s);
        DrawCard(view, s, dt);
        DrawHeart(journey, view, s);
        DrawBelt(journey, view, s, paletteOf);
        DrawQuests(journey, s);
        DrawPromise(journey, view, s);
        // A panel, a chest and the help stand where people's words would be.
        if (s.Panel is null && s.Chest is null && !s.Help) DrawSaid(view, s);
        if (s.Message is { } words)
        {
            var lines = pen.Wrap(words, view.Size.X - 40).ToArray();
            for (var n = 0; n < lines.Length; n++) pen.Centred(lines[n], view.Size.X / 2, view.Size.Y - 62 - (lines.Length - 1 - n) * Line, Pen.Ink);
        }
        if (s.Speed is { } speed) pen.Text(speed, 6, view.Size.Y - 84, Pen.Ink);
        if (s.Chest is { } panel && journey.Opened is { } chest) panel.Draw(journey, view, chest, s.Mode, paletteOf(journey.Here));
        else if (s.Panel is { } open) open.Draw(journey, view, paletteOf(journey.Here));
        else if (s.Talk is { } talk) DrawTalk(journey, view, talk, s.Quests);
        else if (s.Help) DrawHelp(view);
        if (s.Flying is var (picture, from, share)) DrawFlying(view, picture, from, share);
        batch.End();
    }

    private void DrawLock(Journey journey, View view, HudState s, double dt)
    {
        var heading = journey.Curtain.Heading;
        var left = (view.Size.X - DimensionId.Dials * DialWide) / 2;
        pen.Box(left - 4, 0, DimensionId.Dials * DialWide + 8, s.Goal is null ? 52 : 62, Pen.Panel * 0.72f);
        for (var n = 0; n < DimensionId.Dials; n++)
        {
            var dial = (Dial)n;
            var x = left + n * DialWide;
            var chosen = dial == s.Dial;
            // The short way round from where the mark is, or it would go back all the way from the last tick to the first.
            var target = heading[dial] + (chosen && s.IsTurning ? journey.Curtain.TowardNext * 0.85 : 0);
            var off = Math.IEEERemainder(target - _rolls[n], DimensionId.Notches);
            _rolls[n] = _rolled ? _rolls[n] + off * (1 - Math.Exp(-dt * 12)) : target;

            pen.Centred(dial.ToString(), x + DialWide / 2, -1, chosen ? Pen.Lit : Pen.Quiet, Pen.Small);
            DialFace.Draw(pen, x + DialWide / 2, 9 + DialFace.Radius, _rolls[n], chosen);
            pen.Centred($"{DialWords.Number(heading[dial])}", x + DialWide / 2 + 1, 13, chosen ? Pen.Lit : Pen.Ink);
            if (s.Goal is not { } goal) continue;
            // Which way to walk with this dial held to open the place you are looking for, and how many clicks.
            var way = heading.WayTo(goal.Dimension, dial);
            pen.Centred(way == 0 ? "=" : s.Card is not null ? $"{Math.Abs(way)}" : way > 0 ? $"< {way}" : $"{-way} >", x + DialWide / 2, 35, way == 0 ? Pen.Good * 0.7f : Pen.Good, Pen.Small);
        }
        _rolled = true;
        if (s.Card is not null)
        {
            pen.Centred(heading == s.Goal!.Dimension ? $"{s.Goal.Name}: you are there" : $"{s.Goal.Name}: walk either way", view.Size.X / 2, 44, Pen.Lit);
            return;
        }
        // What the next click either way would make of it, on the side to walk to.
        var (name, y, notch) = ($"{s.Dial}: {DialWords.Of(s.Dial, heading[s.Dial])}", s.Goal is null ? 34 : 44, heading[s.Dial]);
        var (half, quiet) = (pen.Width(name) / 2 + 18, s.IsTurning ? Pen.Lit * 0.75f : Pen.Quiet * 0.8f);
        var next = $"< {DialWords.Of(s.Dial, notch + 1)}";
        pen.Centred(name, view.Size.X / 2, y, Pen.Lit);
        pen.Text(next, view.Size.X / 2 - half - pen.Width(next), y, quiet);
        pen.Text($"{DialWords.Of(s.Dial, notch - 1)} >", view.Size.X / 2 + half, y, quiet);
    }

    /// <summary>Where you are, how you are, and which way to go.</summary>
    private void DrawPlace(Journey journey, View view, HudState s)
    {
        var here = journey.Here;
        var whose = journey.Ground is not { } land ? "wild" : land.IsCommon ? "the town" : !journey.IsTheirs(land) ? Words.Whose(land) : land.Claims.Count == 1 && land.Of(journey.Name) is not null ? "yours" : "your team's";
        pen.Text(Words.Whereabouts(here), 6, view.Size.Y - 19, Pen.Ink);
        if (!journey.Curtain.IsWhole) pen.Text($"ahead: {Words.Whereabouts(journey.Curtain.Heading)}", 6, view.Size.Y - 33, Pen.Quiet);

        const int wide = 100;
        var y = view.Size.Y - 45;
        var share = journey.Health / journey.Character.FullHealth;
        pen.Box(6, y, wide + 2, 8, Color.Black * 0.6f);
        pen.Box(7, y + 1, wide, 6, new Color(60, 26, 32));
        pen.Box(7, y + 1, (int)Math.Ceiling(wide * share), 6, share < 0.3 ? new Color(255, 84, 72) : new Color(206, 74, 74));
        pen.Box(7, y + 1, (int)Math.Ceiling(wide * share), 1, Color.White * 0.35f);
        // How much you carry of all you can, thin under how you are.
        var load = Math.Clamp((double)journey.Pack.Weight / journey.Character.Carries, 0, 1);
        pen.Box(6, y + 8, wide + 2, 3, Color.Black * 0.6f);
        pen.Box(7, y + 8, (int)Math.Ceiling(wide * load), 2, load >= 0.97 ? new Color(255, 170, 72) : new Color(150, 146, 128));

        // Beside the bar and not on the line below it, where a full belt would cover it.
        if (s.Lands.Blight.IsOn(here, journey.Body.Column)) pen.Text("corrupted", wide + 14 + pen.Width($"{whose}  "), y - 3, Corrupt);
        pen.Text(whose, wide + 14, y - 3, Pen.Ink);
        if (s.Mode == Mode.Hardcore) pen.Text("hardcore", wide + 14, y + 9, Pen.Ink);

        if (s.Goal is not { } goal) return;
        var clicks = here.ClicksTo(goal.Dimension);
        var walk = Land.Between(journey.Body.Column, goal.X);
        var way = Math.Abs(walk) < 3 ? "right here" : $"{Math.Abs(walk)} {(walk < 0 ? "west" : "east")}";
        var note = clicks == 0 ? $"{goal.Name}: {way}" : $"{goal.Name}: {Words.Count(clicks, "click")}, {way}";
        pen.Text(note, view.Size.X - 6 - pen.Width(note) - (s.Card is null ? 0 : 106), y - 3, Pen.Good);
    }

    /// <summary>The card in hand, big enough to make out, in the corner. It is brought up and put down.</summary>
    private void DrawCard(View view, HudState s, double dt)
    {
        _card = s.Card ?? _card;
        _raised += ((s.Card is null ? 0 : 1) - _raised) * (float)(1 - Math.Exp(-dt * 14));
        if (_card is not { } card || _raised < 0.02f) return;
        cards.Smoothly(() => cards.Draw(card, Cards.HandOf(view) + new Vector2(0, (1 - _raised) * 90), Cards.InHand, 0.05f, Color.White));
    }

    /// <summary>What was on the screen is a card, and goes into the deck.</summary>
    private void DrawFlying(View view, Texture2D picture, Rectangle from, float share)
    {
        // It holds still for a moment, to be looked at.
        var away = MathHelper.SmoothStep(0, 1, Math.Clamp((share - 0.3f) / 0.7f, 0, 1));
        var where = Vector2.Lerp(from.Center.ToVector2(), Cards.HandOf(view) + new Vector2(0, 20 + 70 * Math.Max(0, away - 0.8f) * 5), away);
        cards.Smoothly(() => cards.Draw(picture, where, MathHelper.Lerp(from.Width / (float)Pictures.Wide * (1 - 0.12f * Math.Min(1, share / 0.15f)), Cards.InHand, away), 0.05f * away + 0.25f * MathF.Sin(away * MathF.PI), Color.White));
        if (share < 0.16f) pen.Box(0, 0, view.Size.X, view.Size.Y, Color.White * (0.6f * (1 - share / 0.16f)));
    }

    /// <summary>How much there is left of what everyone is trying to stop, for as long as it knows that somebody is there.</summary>
    private void DrawHeart(Journey journey, View view, HudState s)
    {
        if (s.Heart is not { Mood: not Mood.Asleep } heart || Sight.Between(journey.Here, DimensionId.Bottom) <= 0) return;
        const int wide = 240;
        var (x, y) = ((view.Size.X - wide) / 2, 82);
        pen.Centred("The heart of the darkness", view.Size.X / 2, y - 16, Corrupt);
        pen.Box(x - 1, y - 1, wide + 2, 8, Corrupt * 0.5f);
        pen.Box(x, y, wide, 6, new Color(14, 4, 24));
        pen.Box(x, y, (int)Math.Ceiling(wide * heart.Health), 6, heart.Mood == Mood.Spent ? new Color(150, 255, 150) : new Color(56, 196, 78));
        pen.Box(x, y, (int)Math.Ceiling(wide * heart.Health), 1, Color.White * 0.4f);
        if (heart.Mood == Mood.Spent) pen.Centred("It is spent. Strike it now!", view.Size.X / 2, y + 7, Pen.Lit);
    }

    /// <summary>Where on the picture a place in the row in reach is.</summary>
    public static Rectangle BeltCell(View view, int across) => Grid.Place((view.Size.X - Belt.Across * Grid.Cell + 2) / 2, view.Size.Y - Grid.Cell - 4, across, 0);

    /// <summary>The row in reach, which keys reach the others, and what is in hand if that is in none of them you can see.</summary>
    private void DrawBelt(Journey journey, View view, HudState s, Func<DimensionId, Palette> paletteOf)
    {
        var ((left, top), first) = (BeltCell(view, 0).Location, s.Row * Belt.Across);
        var p = paletteOf(journey.Here);
        for (var n = 0; n < Belt.Across; n++)
        {
            var place = BeltCell(view, n);
            Grid.DrawCell(pen, place, first + n == s.Place ? Pen.Lit : null);
            var item = s.Belt[first + n];
            if (!item.IsNothing) DrawHeld(new Grip(item, false), place);
            // Where empty hands are, or would be if you reached for them.
            else if (first + n == (s.Held == Grip.Empty ? s.Place : Belt.UsualRow * Belt.Across)) DrawHeld(Grip.Empty, place);
            Grid.DrawKey(pen, place, n);
        }
        for (var row = 0; row < Belt.UsualRow; row++) pen.Text(Words.KeyFor(row), left + Belt.Across * Grid.Cell + 4, top - 2 + row * 7, row == s.Row ? Pen.Lit : Pen.Quiet, Pen.Small);
        if (s.Place is null)
        {
            var place = Grid.Place(left - Grid.Cell - 8, top, 0, 0);
            Grid.DrawCell(pen, place, Pen.Lit);
            if (s.Card is null) DrawHeld(s.Held, place);
            else Icons.DrawCard(pen, place);
        }
        pen.Centred(s.Card is not null ? "card" : s.Held.Item == Item.Cutter ? "wire" : !s.Held.Item.IsNothing ? Words.Of(s.Held.Item) : s.Held.Fights ? "fists" : "dig", view.Size.X / 2, top - 10, Pen.Quiet, Pen.Small);

        void DrawHeld(Grip grip, Rectangle place)
        {
            if (grip.Item.IsNothing) Icons.DrawHand(batch, sheet, journey, grip.Fights, place.X + 2, place.Y + 2, p);
            else Icons.DrawKept(batch, sheet, pen, journey, grip.Item, place, p);
        }
    }

    private void DrawQuests(Journey journey, HudState s)
    {
        for (var n = 0; n < s.Quests.Taken.Count; n++)
        {
            var (quest, slain) = s.Quests.Taken[n];
            var done = QuestLog.Progress(quest, slain, journey.Pack);
            var line = done >= quest.Count ? $"{Words.Short(quest)}: tell {(quest.Beast is null ? "Tansy" : "Marrow")}" : $"{Words.Short(quest)} {done}/{quest.Count}";
            pen.Text(line, 6, 66 + n * 14, done >= quest.Count ? Pen.Good : Pen.Ink);
        }
    }

    /// <summary>Says so for as long as there is something to decide about yourself, or somebody to answer.</summary>
    private void DrawPromise(Journey journey, View view, HudState s)
    {
        var you = journey.Character;
        if (s.Panel is not null || s.Chest is not null || s.Talk is not null || s.Help) return;
        var y = 66;
        if (s.Waiting is { } who) Say($"P  {who} wants to team up", Pen.Good);
        if (you.Class == CharacterClass.None) Say("K  choose what you are", Pen.Lit);
        else if (Character.Attributes.Any(you.CanRaise)) Say($"K  {Words.Count(you.Unspent, "point")} to spend", Pen.Lit);

        void Say(string words, Color ink)
        {
            pen.Text(words, view.Size.X - 6 - pen.Width(words), y, ink);
            y += Line;
        }
    }

    private void DrawSaid(View view, HudState s)
    {
        var y = view.Size.Y - 64;
        if (s.Draft is { } draft)
        {
            // Long enough to run off the edge, it slides along to keep its end in sight.
            var shown = draft;
            while (pen.Width(shown) > 330) shown = shown[1..];
            pen.Box(4, y - 1, 350, 17, Pen.Panel * 0.84f);
            pen.Text($"> {shown}_", 8, y, Pen.Lit);
        }
        y -= Line;
        foreach (var (who, words, fade) in s.Said.Reverse())
            foreach (var line in pen.Wrap(who.Length == 0 ? words : $"{who}: {words}", 300).Reverse())
            {
                if (y < 120) return;
                pen.Text(line, 6, y, (who.Length == 0 ? Pen.Quiet : Pen.Ink) * fade);
                y -= 13;
            }
    }

    private void DrawFallen(Journey journey, View view, HudState s)
    {
        pen.Box(0, 0, view.Size.X, view.Size.Y, new Color(40, 6, 14) * 0.55f);
        pen.Centred(s.FelledBy ?? "You have fallen.", view.Size.X / 2, 132, Pen.Ink);
        pen.Centred($"You wake {(s.Goal is { Name: "Home" } ? "at home" : "somewhere safe")} in {Math.Ceiling(journey.Fallen):0}", view.Size.X / 2, 150, Pen.Quiet);
    }

    private void DrawTalk(Journey journey, View view, Conversation talk, QuestLog quests)
    {
        const int wide = 476;
        var words = pen.Wrap(talk.Words, wide - 24).ToArray();
        var h = 34 + words.Length * Line + talk.Offers.Count * 32 + (quests.Taken.Count > 0 && talk.Offers.Count > 0 ? 8 + quests.Taken.Count * Line : 0) + 20;
        var (x, y) = ((view.Size.X - wide) / 2, 68);
        pen.Box(x, y, wide, h, Pen.Panel * 0.88f);
        pen.Box(x, y, wide, 1, Pen.Lit * 0.6f);
        pen.Text(talk.With.Name, x + 12, y + 6, Pen.Lit);
        pen.Text(talk.With.Calling, x + 20 + pen.Width(talk.With.Name), y + 6, Pen.Quiet);
        y += 26;
        foreach (var line in words)
        {
            pen.Text(line, x + 12, y, Pen.Ink);
            y += Line;
        }
        y += 6;
        for (var n = 0; n < talk.Offers.Count; n++, y += 32)
        {
            var offer = talk.Offers[n];
            var taken = quests.Taken.Any(t => t.Quest == offer);
            pen.Text($"{n + 1}  {Words.Of(offer)}", x + 12, y, taken ? Pen.Quiet : Pen.Lit);
            var reward = taken ? "taken" : Words.Reward(offer);
            pen.Text(reward, x + wide - 12 - pen.Width(reward), y, taken ? Pen.Quiet : Pen.Good);
            pen.Text(Words.Where(offer), x + 28, y + 13, Pen.Quiet);
        }
        if (talk.Offers.Count > 0 && quests.Taken.Count > 0)
        {
            y += 4;
            for (var n = 0; n < quests.Taken.Count; n++, y += Line)
            {
                var (quest, slain) = quests.Taken[n];
                pen.Text($"{n + 4}  give up: {Words.Of(quest)}, {QuestLog.Progress(quest, slain, journey.Pack)} so far", x + 12, y, Pen.Quiet);
            }
        }
        pen.Text(talk.Offers.Count > 0 ? "V  goodbye" : "V  go on      Esc  goodbye", x + 12, y + 2, Pen.Quiet);
    }

    private void DrawHelp(View view)
    {
        string[] lines =
        [
            "A D  walk      Space  jump      Shift  run      W S  up and down a ladder",
            "Q E  choose a dial      Walk without R to stay in this dimension",
            "R  hold it and walk through shadow: right turns the dial counterclockwise",
            "N  make a card of this place      F  take out your cards",
            "Hold a card up and walk, left or right: it takes you to what is on it",
            "Left click  dig      Right click  build, or press a button",
            "1-0 or wheel  what is in hand.  Hold Shift, Ctrl or Alt  three more rows",
            "T  make things: start by cutting trees for a work bench",
            "X  your weapon, or put it away: left click swings it",
            "C  take out your claim stone, then right click to claim land",
            "K  what you are      I  what you carry      P  your team, and who is here",
            "V  talk, open something or press a button      Z  pick up what is lying here",
            "B  show the way home, or to town",
            "Enter  speak to others      F11  full screen      Esc  leave",
            "H  hide or show this",
        ];
        var (w, h) = (472, lines.Length * Line + 14);
        var (x, y) = ((view.Size.X - w) / 2, (view.Size.Y - h) / 2 + 4);
        pen.Box(x, y, w, h, Pen.Panel * 0.84f);
        for (var n = 0; n < lines.Length; n++) pen.Centred(lines[n], view.Size.X / 2, y + 7 + n * Line, n is >= 2 and <= 4 ? Pen.Lit : Pen.Ink);
    }
}

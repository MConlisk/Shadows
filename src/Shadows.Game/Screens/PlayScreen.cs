using System.Net.Sockets;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;
using Shadows.Game.Look;
using Shadows.Net;

namespace Shadows.Game.Screens;

/// <summary>Walking about in a world, wherever it is hosted.</summary>
internal sealed class PlayScreen : IScreen
{
    private const double MessageTime = 4.5, SaidTime = 12;
    /// <summary>Seconds a new card takes from the screen to the deck.</summary>
    private const double FlyTime = 1.1;

    private enum Guide { Off, Home, Town }

    private readonly Shell _shell;
    private readonly Sitting _sitting;
    private readonly Controls _controls;
    private readonly List<(string Who, string Words, double At)> _said = [];
    private Intent _want;
    private Guide _guide;
    private string? _message, _draft, _felledBy;
    private double _messageLeft, _time, _hurtAt = -1, _healthBefore, _frameTime = Journey.Tick;
    private float _swingWay;
    private bool _help, _showSpeed, _begun, _hintedWeapon;
    private Trade? _talking;
    private int _lore;
    /// <summary>A card is to be made of whatever is drawn next, and how many there were before it.</summary>
    private bool _isSnapping;
    private int _cardsBefore;
    /// <summary>The picture for it, on its way from the screen to the deck.</summary>
    private (Microsoft.Xna.Framework.Graphics.Texture2D Picture, Microsoft.Xna.Framework.Rectangle From, double At)? _snapped;
    private bool _isGiven = true;

    private PlayScreen(Shell shell, Sitting sitting) => (_shell, _sitting, _controls) = (shell, sitting, new Controls(shell.Input));

    /// <summary>Sits down to play, or says on the title screen why it couldn't.</summary>
    public static IScreen Open(Shell shell, Func<Sitting> sit)
    {
        try { return new PlayScreen(shell, sit()); }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied) { return new TitleScreen(shell, "That port is already in use on this computer. Try another."); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or SocketException) { return new TitleScreen(shell, e.Message); }
    }

    private Stage Stage => _shell.Stage;
    /// <summary>Whatever a key has opened over the land.</summary>
    private IPanel? Panel => Stage.Panels.FirstOrDefault(p => p.IsOpen);

    public IScreen? Step()
    {
        _time += Journey.Tick;
        _sitting.Hear();
        if (_sitting.Ending is { } ending) return new TitleScreen(_shell, _sitting.Leave() ?? ending);
        if (_sitting.TakeTrouble() is { } trouble) Say(trouble);
        if (_sitting.Guest is not { Journey: { } journey, Lands: { } lands } guest)
            return _shell.Input.Tapped(Keys.Escape) ? new TitleScreen(_shell, _sitting.Leave()) : this;
        if (!_begun) Begin(guest);
        Stage.PackPanel.Know(guest.Belt);
        Stage.DeckPanel.Know(lands.Town, c => IsTheirs(guest, journey, c));
        if (!_isGiven && journey.Deck.All.Count > _cardsBefore)
        {
            Stage.Pictures.Give(journey.Deck.Taken[^1]);
            _isGiven = true;
        }
        Stage.TeamPanel.Know(guest.Company, Home(guest) is { } at ? guest.Claims.StrongholdOf(at.Holder) : null);

        if (_draft is not null) Type(guest);
        else if (_shell.Input.Tapped(Keys.Escape))
        {
            if (_talking is null && Panel is null && journey.Opened is null)
            {
                if (_controls.Card is null) return new TitleScreen(_shell, _sitting.Leave());
                _controls.HoldUp(null);
            }
            // Someone new is still to be told how everything works, whether or not they have said who they are.
            if (Stage.Creator.IsOpen) Stage.Creator.Close();
            else PutAway(guest, journey);
        }
        else
        {
            if (Stage.Creator.IsOpen)
            {
                Create(guest, journey);
                return Finish(guest, journey);
            }
            if (journey.Opened is { } chest) Store(guest, journey, chest);
            else if (Panel is { } panel) Choose(guest, journey, panel);
            else if (_shell.Input.Tapped(Keys.Enter)) _draft = "";
            // With a wire cutter in hand, that is for taking up wire.
            else if (_shell.Input.RightClicked && _controls.Held.Item != Item.Cutter) TryUse(guest, journey, Stage.View.SpotAt(_shell.Input.Mouse));
            foreach (var (key, opens) in new (Keys, IPanel)[] { (Keys.T, Stage.Workshop), (Keys.I, Stage.PackPanel), (Keys.K, Stage.CharacterPanel), (Keys.P, Stage.TeamPanel), (Keys.F, Stage.DeckPanel) })
            {
                if (!_shell.Input.Tapped(key) || journey.Fallen > 0) continue;
                var wasOpen = opens.IsOpen;
                PutAway(guest, journey);
                // There is nothing to say about someone until they have said what they are.
                if (!wasOpen && opens == Stage.CharacterPanel && journey.Character.Class == CharacterClass.None) Stage.Creator.Open(journey, _shell.Profile.Looks);
                else if (!wasOpen) opens.Open(journey);
                if (opens != Stage.DeckPanel) continue;
                // The one in hand goes back among the others, and it is the first to be seen.
                if (_controls.Card is { } held) Stage.DeckPanel.Show(held);
                _controls.HoldUp(null);
            }
            if (_shell.Input.Tapped(Keys.N) && journey.Fallen <= 0 && _isGiven) Snap(guest, journey);
            if (_shell.Input.Tapped(Keys.Z)) guest.PickUp();
            if (_shell.Input.Tapped(Keys.G) && IsShutIn(guest, journey)) guest.AskOut();
            if (_shell.Input.Tapped(Keys.H)) _help = !_help;
            if (_shell.Input.Tapped(Keys.F3)) _showSpeed = !_showSpeed;
            if (_shell.Input.Tapped(Keys.B)) TurnGuide(guest);
            Converse(guest, journey, lands.Town);
        }
        return Finish(guest, journey);
    }

    /// <summary>The end of every step: does what the keys say, and hears what came of it.</summary>
    private PlayScreen Finish(Guest guest, Journey journey)
    {
        _want = _controls.Read(Stage.View, _draft is not null ? Busy.Typing : Panel is { IsWhole: true } ? Busy.Away : _talking is not null ? Busy.Talking : Panel is DeckPanel ? Busy.Flipping : Panel is not null || journey.Opened is not null ? Busy.Choosing : Busy.No, journey, guest.Belt);
        guest.Act(_want);
        Notice(guest, journey);
        if ((_messageLeft -= Journey.Tick) <= 0) _message = null;
        return this;
    }

    public void Draw(double dt)
    {
        var (view, pen) = (Stage.View, Stage.Pen);
        if (_sitting.Guest is not { Journey: { } journey, Lands: { } lands } guest)
        {
            pen.Batch.GraphicsDevice.SetRenderTarget(Stage.Frame);
            pen.Batch.GraphicsDevice.Clear(Pen.Panel);
            pen.Batch.Begin(samplerState: Microsoft.Xna.Framework.Graphics.SamplerState.PointClamp);
            pen.Centred(_sitting.Doing, view.Size.X / 2, view.Size.Y / 2 - 8, Pen.Ink);
            pen.Batch.End();
            return;
        }

        _frameTime += (dt - _frameTime) * 0.05;
        view.Follow(journey.Body, dt);
        Stage.Pictures.Develop(lands, guest.Claims, _time);
        var aim = _controls.Aim is { } a && Near(journey, a) && !_controls.Held.Fights && !_isSnapping ? _controls.Aim : null;
        // Before a claim stone is set down, what it would do can be seen.
        var claim = aim is { } set && _want.Holding == Tile.ClaimStone ? journey.ForeseeClaim(set) : null;
        Stage.Scene.Draw(Stage.Frame, view, new Sights(journey, guest.Claims, lands, [.. journey.InSight(guest.Others)], aim,
            journey.Swing < 1 ? (_swingWay, (float)journey.Swing) : null, Ready(guest.Quests, journey),
            _talking is null && journey.Fallen <= 0 ? lands.Town.Beside(journey.Here, journey.Body.X, journey.Body.Feet)?.Trade : null, _time - _hurtAt < 0.14, _time, claim?.Land,
            aim is { } on && !_want.Down && journey.WouldRide(on, _want.Holding), Seen: _sitting.Seen, Heart: guest.Heart));
        if (_isSnapping) Photograph(journey);

        var home = Home(guest);
        Stage.Hud.Draw(journey, view, new HudState
        {
            Dial = _controls.Dial, IsTurning = _want.Turning is not null, Lands = lands, Belt = guest.Belt, Row = _controls.Row, Held = _controls.Held, Place = _controls.PlaceInHand(guest.Belt), Mode = guest.Mode, Panel = Panel, Chest = journey.Opened is null ? null : Stage.ChestPanel, Quests = guest.Quests,
            Card = _controls.Card is { } inHand ? journey.Deck[inHand] : null, Heart = guest.Heart,
            Flying = _snapped is var (picture, from, at) && (_time - at) / FlyTime is < 1 and var share ? (picture, from, (float)share) : null,
            Goal = journey.Deck[_controls.Card] is { } card ? new Goal(Words.Of(card, lands.Town, IsTheirs(guest, journey, card)), card.Dimension, card.X) : _guide switch
            {
                Guide.Home when home is not null => new Goal("Home", home.Dimension, home.X),
                Guide.Town => new Goal("Town", Town.Dimension, lands.Town.Middle),
                _ => null,
            },
            Talk = _talking is { } trade ? Conversation(trade, guest, lands.Town) : null,
            Said = [.. _said.TakeLast(12).Select(s => (s.Who, s.Words, _draft is not null ? 1f : (float)Math.Clamp(SaidTime - (_time - s.At), 0, 1))).Where(s => s.Item3 > 0)],
            Draft = _draft, Message = claim is var (outcome, land) ? Words.Foreseen(outcome, land, guest.Named) : _message ?? AboutWire(journey, aim), Waiting = guest.Company.FirstOrDefault(p => p.Bond == Bond.AskedYou && !(p.HasTeam && journey.Team.Count > 0)).Name, FelledBy = _felledBy, Help = _help,
            Speed = _showSpeed ? $"{1 / _frameTime:0} frames a second. Column {journey.Body.Column}, row {journey.Body.Feet:0}. Put right {guest.Corrections} times." : null,
        }, Stage.Scene.PaletteOf, dt);
    }

    public void Dispose() => _sitting.Dispose();

    private void Begin(Guest guest)
    {
        _begun = true;
        var home = Home(guest);
        _help = home is null && guest.Quests is { Finished: 0, Taken.Count: 0 };
        _guide = home is null ? Guide.Off : Guide.Home;
        _healthBefore = guest.Journey!.Health;
        foreach (var panel in Stage.Panels) panel.Close();
        Stage.Pictures.Open(_sitting.CardsPath);
        Stage.DeckPanel.Show(0);
        if (guest.Journey.Character.Class == CharacterClass.None)
        {
            if (_shell.Profile.Looks is { } usual) guest.Dress(usual);
            if (_sitting.IsKept) Stage.Creator.Open(guest.Journey, _shell.Profile.Looks);
        }
        Hear("", Words.About(guest.Mode));
        if (_sitting.Port is not { } port) return;
        var ending = port == Door.UsualPort ? "" : $":{port}";
        Hear("", $"Others can join you. On this network: {string.Join(" or ", Door.LocalAddresses().Take(2).Select(a => a + ending).DefaultIfEmpty("no network found"))}");
        Hear("", $"From anywhere else, your router has to pass port {port} on to this computer.");
    }

    /// <summary>Whether what is on a card is on land of theirs.</summary>
    private static bool IsTheirs(Guest guest, Journey journey, Card card) => guest.Claims.At(card.Dimension, card.X) is { } land && journey.IsTheirs(land);

    /// <summary>Has a card made of where they are. The picture for it is whatever is drawn next.</summary>
    private void Snap(Guest guest, Journey journey)
    {
        // It says so if there is no room for one.
        guest.Snap();
        (_isSnapping, _cardsBefore) = (!journey.Deck.IsFull, journey.Deck.All.Count);
    }

    private void Photograph(Journey journey)
    {
        var part = Pictures.Frame(Stage.View, journey.Body);
        (_snapped, _isSnapping, _isGiven) = ((Stage.Pictures.Take(Stage.Frame, part), part, _time), false, false);
        Stage.Pen.Batch.GraphicsDevice.SetRenderTarget(Stage.Frame);
    }

    /// <summary>Whatever is open over the land goes, so that something else can.</summary>
    private void PutAway(Guest guest, Journey journey)
    {
        (_talking, _help) = (null, false);
        Panel?.Close();
        if (journey.Opened is not null) guest.Shut();
    }

    private void Store(Guest guest, Journey journey, Chest chest)
    {
        if (Stage.ChestPanel.Step(_shell.Input, Stage.View, journey, chest) is not var (item, count, isOut)) return;
        if (isOut) guest.TakeOut(item, count);
        else guest.PutIn(item, count);
    }

    /// <summary>Opens a chest, presses a button or sets a detector that was clicked on, or says why it won't. A generator says how it is doing.</summary>
    private void TryUse(Guest guest, Journey journey, Spot spot)
    {
        if (!Near(journey, spot) || journey.Fallen > 0) return;
        var (land, part) = (guest.Claims.At(journey.Curtain.At(spot.X), spot.X), journey.FittingAt(spot).Part);
        if (journey.CanOpen(spot))
        {
            PutAway(guest, journey);
            guest.Open(spot);
        }
        else if (journey.CanWork(spot)) guest.Work(spot);
        else if (journey.StoreAt(spot) is not null && land is not null) Say(Words.Shut(land, guest.Mode));
        else if (part.IsGenerator()) Say(Running(journey, spot, part));
        else if (part != Part.Button && !part.IsDetector()) return;
        else if (land is not null && !journey.IsTheirs(land)) Say(Words.Unanswered(land));
        else if (part.IsDetector() && !journey.Character.IsBuilder) Say("Only a builder can change what a detector looks for.");
    }

    /// <summary>Why what is in hand didn't go where it was just put, if it is for a building that works and that isn't plain to see.</summary>
    private static string? WhyNot(Journey journey, Spot spot, Item item)
    {
        var (column, fitting) = (journey.ColumnAt(spot.X), journey.FittingAt(spot));
        if (item == Item.Cutter) return fitting.HasWire ? null : Words.WhyNot(item, journey.Has(Part.Wire) > 0);
        if (journey.Has(item) == 0 || !column[spot.Row].IsOpen() || (item.AsTile is not null && journey.Body.Covers(spot))) return null;
        // It is there now, or something else that can be seen is. A generator that will never run where it is says so at once.
        if (fitting.Part.IsGenerator() && journey.StoreAt(spot) is null) return Running(journey, spot, fitting.Part);
        if (fitting.Part != Part.None) return item.AsTile is null || journey.StoreAt(spot) is not null || journey.CanWork(spot) ? null : Words.InFront(fitting.Part);
        var (isOnFloor, isUnderRoof) = (column[spot.Row + 1].IsSolid(), column[spot.Row - 1].IsSolid());
        return Words.WhyNot(item, item.AsPart is not { } part || (part.Hangs() && column.HasWall(spot.Row)) || (part.Stands() && isOnFloor) || (part.IsUnderfoot() && (isOnFloor || isUnderRoof)));
    }

    private static string Running(Journey journey, Spot spot, Part part) => Words.Running(part, journey.FittingAt(spot).IsOn, journey.WhyIdle(spot, part), journey.PowerAt(spot));

    /// <summary>What there is to know about the wire somebody with a wire cutter in hand is pointing at.</summary>
    private static string? AboutWire(Journey journey, Spot? aim) =>
        journey.IsWiring && aim is { } spot && journey.FittingAt(spot).HasWire && journey.PowerAt(spot) is var (made, asked) ? Words.Balance(made, asked) : null;

    /// <summary>Asks for whatever was chosen in the panel that is open.</summary>
    private void Choose(Guest guest, Journey journey, IPanel panel)
    {
        if (journey.Fallen > 0)
        {
            panel.Close();
            return;
        }
        if (panel is Workshop workshop)
        {
            var order = workshop.Step(_shell.Input, Stage.View, journey);
            if (order.Upgrade is { } station) guest.Upgrade(station);
            if (order.Make is { } recipe) for (var n = 0; n < order.Times; n++) guest.Make(recipe);
        }
        else if (panel is TeamPanel team)
        {
            var (with, without) = team.Step(_shell.Input, Stage.View);
            if (with is not null) guest.TeamUp(with);
            if (without is not null) guest.PartWith(without);
        }
        else if (panel is DeckPanel deck)
        {
            var (held, away) = deck.Step(_shell.Input, Stage.View, journey);
            if (away is { } gone && journey.Deck[gone] is { } card)
            {
                guest.Discard(gone);
                // Two can be of the very same place.
                if (journey.Deck.All.Count(c => c == card) == 1) Stage.Pictures.Forget(card);
            }
            if (held is null) return;
            panel.Close();
            _controls.HoldUp(held);
        }
        else if (panel is PackPanel pack)
        {
            var (item, count, belt) = pack.Step(_shell.Input, Stage.View, journey);
            if (belt is not null) guest.Arrange(belt);
            if (count > 0) guest.Drop(item, count);
        }
        else if (panel is CharacterPanel character)
        {
            var decision = character.Step(_shell.Input, Stage.View, journey);
            if (decision.Raise is { } kind) guest.Raise(kind);
            if (!decision.Dress) return;
            panel.Close();
            Stage.Creator.Open(journey);
        }
    }

    /// <summary>Waits for someone to settle on who they are. It hides the world, so anything that hurts them ends it.</summary>
    private void Create(Guest guest, Journey journey)
    {
        var made = Stage.Creator.Step(_shell.Input, Stage.View);
        if (made is { } creation)
        {
            if (creation.Be is { } who) guest.Choose(who);
            guest.Dress(creation.Looks);
            _shell.Profile.Remember(creation.Looks);
        }
        if (made is not null || journey.Health < _healthBefore || journey.Fallen > 0) Stage.Creator.Close();
    }

    /// <summary>On someone's land in a world where nothing there can be broken.</summary>
    private static bool IsShutIn(Guest guest, Journey journey) => guest.Mode == Mode.Normal && journey.Ground is { IsCommon: false } land && !journey.IsTheirs(land);

    /// <summary>Where the way home leads: to your own claim stone, or while you carry it, to your team's.</summary>
    private static Claim? Home(Guest guest) => guest.Claims.HomeOf(guest.Named);

    private void TurnGuide(Guest guest)
    {
        _guide = _guide switch { Guide.Off when Home(guest) is not null => Guide.Home, Guide.Off or Guide.Home => Guide.Town, _ => Guide.Off };
        Say(_guide switch { Guide.Home => "The arrows under the dials lead home: which way to walk, and how many clicks.", Guide.Town => "The arrows under the dials lead to town: which way to walk, and how many clicks.", _ => "The way is hidden." });
    }

    private void Converse(Guest guest, Journey journey, Town town)
    {
        var beside = journey.Fallen > 0 ? null : town.Beside(journey.Here, journey.Body.X, journey.Body.Feet);
        if (_talking is { } trade)
        {
            if (beside?.Trade != trade) _talking = null;
            else if (_shell.Input.Tapped(Keys.V))
            {
                if (trade == Trade.Lore) _lore++;
                else _talking = null;
            }
            else
                for (var n = 0; n < QuestLog.OffersEach + QuestLog.Most; n++)
                    if (_shell.Input.Tapped(Keys.D1 + n))
                        if (n < QuestLog.OffersEach) guest.Take(trade, n);
                        else guest.GiveUp(n - QuestLog.OffersEach);
            return;
        }
        if (!_shell.Input.Tapped(Keys.V)) return;
        if (beside is not null)
        {
            PutAway(guest, journey);
            _talking = beside.Trade;
            guest.Talk(beside.Trade);
        }
        else if (journey.Opened is not null) PutAway(guest, journey);
        else if (journey.UsefulNear() is { } spot) TryUse(guest, journey, spot);
    }

    private Conversation Conversation(Trade trade, Guest guest, Town town)
    {
        var who = town.Villagers.First(v => v.Trade == trade);
        var lore = Words.Lore(guest.Claims.Of(guest.Named) is not null, guest.Lands!.Blight.FromTown);
        return trade == Trade.Lore
            ? new(who, lore[_lore % lore.Count], [])
            : new(who, Words.Greeting(trade, guest.Quests.Taken.Any(t => t.Quest.From == trade), guest.Lands.Blight.HasTown), guest.Lands.Blight.HasTown ? [] : guest.Quests.Offers(guest.Named, trade));
    }

    private void Type(Guest guest)
    {
        foreach (var letter in _shell.Input.Typed)
            if (letter == '\b') _draft = _draft!.Length == 0 ? "" : _draft[..^1];
            else if (!char.IsControl(letter) && _draft!.Length < Wire.LongestSaying) _draft += letter;
        if (_shell.Input.Tapped(Keys.Escape)) _draft = null;
        else if (_shell.Input.Tapped(Keys.Enter))
        {
            if (!string.IsNullOrWhiteSpace(_draft)) guest.Speak(_draft);
            _draft = null;
        }
    }

    /// <summary>Puts into words whatever just happened that can't be seen.</summary>
    private void Notice(Guest guest, Journey journey)
    {
        while (guest.TryGetSaying(out var said)) Hear(said.Who, said.Words);
        var told = new List<string>();
        while (guest.TryGetNotice(out var notice))
        {
            var words = Words.Of(notice, guest.Named);
            if (notice.Kind == NoticeKind.Fell) _felledBy = words;
            else if (told.LastOrDefault() != words) told.Add(words);
            if (notice.Kind is NoticeKind.Claimed || notice is { Kind: NoticeKind.Combined, Who: "" }) _guide = Guide.Home;
        }
        if (told.Count > 0) Say(string.Join(' ', told));
        // Corrupted land wears them away without a blow being struck.
        if (journey.Health < _healthBefore - 1) _hurtAt = _time;
        _healthBefore = journey.Health;
        if (journey.Swung is { } at)
        {
            _swingWay = MathF.Atan2((float)(at.Row + 0.5 - journey.Body.Waist), (float)(at.X + 0.5 - journey.Body.X));
            if (!_hintedWeapon && journey.CanDig(at) && journey.Swung == _controls.Aim && guest.Heart is null && !guest.Others.Any(o => Math.Abs(o.X - journey.Body.X) < 12))
            {
                _hintedWeapon = true;
                Say("That is for fighting. Press X to put it away and dig.");
            }
        }
        if (_shell.Input.RightClicked && _want.Holding == Tile.ClaimStone && _want.Place is { } set && journey.Has(Tile.ClaimStone) > 0 && Near(journey, set)
            && guest.Claims.MayBuild(guest.Named, journey.Curtain.At(set.X), set.X) && !journey.TileAt(set.X, set.Row).IsChest() && !journey.CanPlace(set, Tile.ClaimStone)) Say("Set your claim stone in an open space, on the ground or against a wall.");
        if ((_controls.Held.Item == Item.Cutter ? _shell.Input.LeftClicked : _shell.Input.RightClicked) && _want.Place is { } put && Near(journey, put) && journey.Fallen <= 0
            && guest.Claims.MayBuild(guest.Named, journey.Curtain.At(put.X), put.X) && !journey.CanPlace(put, _want.Holding, _want.Down) && WhyNot(journey, put, _want.Holding) is { } why) Say(why);
        if (_want.Dig is { } hard && journey.Lacks(hard) is var (tool, least)) Say($"That is too hard. It takes {Words.Some(new Item(tool, least), 1)} or better{(journey.Pack.Best(tool) >= least ? $", and {least.Asks()} skill to use one" : "")}.");
        if (_want.Dig is { } dig && journey.Digging is not null && guest.Claims.At(journey.Curtain.At(dig.X), dig.X) is { } theirs && !journey.IsTheirs(theirs))
            Say($"This is {Words.Whose(theirs)} land. You can break in, but it is slow, and you can't build here.");
        else if (_shell.Input.LeftClicked && _want.Dig is { } stone && Near(journey, stone) && journey.TeammatesStone(stone) is { } mate) Say($"That is {mate.Holder}'s claim stone. Only they can take it up.");
        else if (_shell.Input.LeftClicked && _want.Dig is { } tried && Near(journey, tried) && journey.TileAt(tried.X, tried.Row).DigTime() is not null && guest.Claims.At(journey.Curtain.At(tried.X), tried.X) is { } held && !journey.IsTheirs(held))
            Say(held.IsCommon ? "Nobody may dig up the town." : $"This is {Words.Whose(held)} land, and {(held.Claims.Count == 1 ? "their claim stone protects" : "their claim stones protect")} it.{(IsShutIn(guest, journey) ? " Press G to be let out." : "")}");
        if (journey.Curtain.HeldByClaim) Say(guest.Lands!.Town.IsNear(journey.Body.Column, Curtain.Reach + 1) && journey.Here == Town.Dimension
            ? "The town holds together. Shadow opens again past its gates." : "A claim holds the land ahead in one piece. Shadow opens again on its far side.");
    }

    private static Trade[] Ready(QuestLog quests, Journey journey) =>
        [.. quests.Taken.Where(t => QuestLog.Progress(t.Quest, t.Slain, journey.Pack) >= t.Quest.Count).Select(t => t.Quest.From).Distinct()];

    private static bool Near(Journey journey, Spot s) =>
        Math.Pow(s.X + 0.5 - journey.Body.X, 2) + Math.Pow(s.Row + 0.5 - journey.Body.Waist, 2) <= Journey.ArmsLength * Journey.ArmsLength;

    private void Say(string words) => (_message, _messageLeft) = (words, MessageTime + words.Length * 0.03);

    private void Hear(string who, string words) => _said.Add((who, words, _time));
}

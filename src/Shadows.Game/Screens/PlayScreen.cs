using System.Net.Sockets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Dimensions;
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
    private const double MessageTime = 4.5, SaidTime = 12, GainTime = 3.5;
    /// <summary>Seconds a new card takes from the screen to the deck.</summary>
    private const double FlyTime = 1.1;
    /// <summary>Lines of what was said and what happened that can still be read in the menu.</summary>
    private const int Remembered = 300;
    /// <summary>Seconds that what they have in mind is shown after it has been chosen, before it fades.</summary>
    private const double MindTime = 1.6;

    private readonly Shell _shell;
    private readonly Sitting _sitting;
    private readonly Controls _controls;
    private readonly List<(string Who, string Words, double At)> _said = [];
    private readonly List<(string Who, string Words)> _log = [];
    private Intent _want;
    private string? _message, _draft, _felledBy;
    /// <summary>Where you were a tick ago.</summary>
    private Stance? _before;
    private double _messageLeft, _time, _hurtAt = -1, _healthBefore, _frameTime = Journey.Tick;
    private float _swingWay;
    private bool _begun, _hintedWeapon, _isNew, _isLeaving;
    private double _mindAt = double.NegativeInfinity;
    /// <summary>When the ripple through shadow began, for as long as there is anything of it to be seen.</summary>
    private double _warpAt = double.NegativeInfinity;
    /// <summary>Whether all there was to see was one dimension, the last time they were looked at.</summary>
    private bool _wasWhole;
    /// <summary>The dimension that was last all there was to see.</summary>
    private DimensionId _realized;
    /// <summary>Where they stood a tick ago, so that being put somewhere else is not taken for a walk through shadow.</summary>
    private double _lastX;
    private Trade? _talking;
    /// <summary>The vendor they are talking to, by the number of the visit.</summary>
    private int? _hailed;
    /// <summary>Where in the menu whatever is open was opened from, so that it can be gone back to.</summary>
    private MenuRow? _cameFrom;
    /// <summary>When a round of the darkness ended, for as long as there is anything of that to be seen, and how.</summary>
    private (Rounds Rounds, double At)? _turned;
    private int _round;
    private int _lore;
    private readonly Lessons _lessons = new();
    /// <summary>What came into their hands, to be shown for a moment.</summary>
    private readonly List<(Item What, int Count, double At)> _gains = [];
    /// <summary>A card is to be made of whatever is drawn next, and how many there were before it.</summary>
    private bool _isSnapping;
    private int _cardsBefore;
    /// <summary>The picture for it, on its way from the screen to the deck.</summary>
    private (Microsoft.Xna.Framework.Graphics.Texture2D Picture, Microsoft.Xna.Framework.Rectangle From, double At)? _snapped;
    private bool _isGiven = true;
    private readonly HashSet<Item> _explained = [];
    private readonly List<string> _told = [];
    private readonly List<(Sighting Who, float Clarity)> _sight = [];
    private readonly List<(string Who, string Words, float Fade)> _saidShown = [];
    private readonly List<(Item What, int Count, float Fade)> _gainsShown = [];
    private readonly (Keys Key, IPanel Panel)[] _panelKeys;
    private static readonly (Keys Key, MenuRow Row)[] MenuKeys = [(Keys.J, MenuRow.Jobs), (Keys.M, MenuRow.Messages), (Keys.H, MenuRow.Keys)];
    private static readonly Trade[] NoReady = [];

    private PlayScreen(Shell shell, Sitting sitting)
    {
        (_shell, _sitting, _controls) = (shell, sitting, new Controls(shell.Input));
        _panelKeys = [(Keys.T, Stage.Workshop), (Keys.I, Stage.PackPanel), (Keys.K, Stage.CharacterPanel), (Keys.P, Stage.TeamPanel), (Keys.F, Stage.DeckPanel)];
    }

    /// <summary>Sits down to play, or says on the title screen why it couldn't.</summary>
    public static IScreen Open(Shell shell, Func<Sitting> sit)
    {
        try { return new PlayScreen(shell, sit()); }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied) { return new TitleScreen(shell, "That port is already in use on this computer. Try another."); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or SocketException) { return new TitleScreen(shell, e.Message); }
    }

    private Stage Stage => _shell.Stage;
    /// <summary>Whatever a key has opened over the land.</summary>
    private IPanel? Panel
    {
        get
        {
            foreach (var panel in Stage.Panels) if (panel.IsOpen) return panel;
            return null;
        }
    }

    public IScreen? Step()
    {
        _time += Journey.Tick;
        _sitting.Hear();
        if (_sitting.Ending is { } ending) return new TitleScreen(_shell, _sitting.Leave() ?? ending);
        if (_sitting.TakeTrouble() is { } trouble) Say(trouble);
        if (_sitting.Guest is not { Journey: { } journey, Lands: { } lands } guest)
            return _shell.Input.Tapped(Keys.Escape) ? new TitleScreen(_shell, _sitting.Leave()) : this;
        if (!_begun) Begin(guest);
        _before = Stance.Of(journey.Body);
        Stage.PackPanel.Know(guest.Belt);
        Stage.DeckPanel.Know(c => NameOf(guest, journey, c), guest.Sealed);
        Stage.Menu.Know(new Reading { Quests = guest.Quests, Log = _log, World = AboutWorld(guest, journey), Shows = _shell.Profile.Shows, Waiting = Waiting(guest, journey) });
        if (!_isGiven && journey.Deck.All.Count > _cardsBefore)
        {
            Stage.Pictures.Give(journey.Deck.Taken[^1]);
            _isGiven = true;
        }
        Stage.TeamPanel.Know(guest.Company, Home(guest) is { } at ? guest.Claims.StrongholdOf(at.Holder) : null);

        if (_draft is not null) Type(guest);
        else if (_shell.Input.Tapped(Keys.Escape)) Escape(guest, journey);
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
            foreach (var (key, opens) in _panelKeys)
                if (_shell.Input.Tapped(key) && journey.Fallen <= 0) Turn(guest, journey, opens);
            foreach (var (key, row) in MenuKeys)
            {
                if (!_shell.Input.Tapped(key)) continue;
                var wasThere = Stage.Menu.IsAt(row);
                PutAway(guest, journey);
                if (!wasThere) Stage.Menu.Open(row);
            }
            if (_shell.Input.Tapped(Keys.N) && journey.Fallen <= 0 && _isGiven) Snap(guest, journey);
            if (_shell.Input.Tapped(Keys.Z)) guest.PickUp();
            if (_shell.Input.Tapped(Keys.B) && journey.Fallen <= 0) TryMend(guest, journey);
            if (_shell.Input.Tapped(Keys.G) && IsShutIn(guest, journey)) guest.AskOut();
            if (_shell.Input.Tapped(Keys.F3)) _shell.Profile.Remember(_shell.Profile.Shows.Turn(Shown.Speed));
            Converse(guest, journey, lands.Town);
        }
        return _isLeaving ? new TitleScreen(_shell, _sitting.Leave()) : Finish(guest, journey);
    }

    /// <summary>One thing back from wherever they are: out of what is open, or into the menu.</summary>
    private void Escape(Guest guest, Journey journey)
    {
        // Someone new is still to be told what there is to know, whether or not they have said who they are.
        if (Stage.Creator.IsOpen) Stage.Creator.Close();
        else if (_talking is not null || Panel is not null || journey.Opened is not null)
        {
            var from = Panel is MenuPanel ? null : _cameFrom;
            PutAway(guest, journey);
            if (from is { } row) Stage.Menu.Open(row);
        }
        else if (_controls.Card is not null) _controls.HoldUp(null);
        else Stage.Menu.Open(MenuRow.Back);
    }

    /// <summary>Opens something over the land, or puts it away if it was open.</summary>
    private void Turn(Guest guest, Journey journey, IPanel opens)
    {
        var wasOpen = opens.IsOpen;
        PutAway(guest, journey);
        // There is nothing to say about someone until they have said what they are.
        if (!wasOpen && opens == Stage.CharacterPanel && journey.Character.Class == CharacterClass.None) Stage.Creator.Open(journey, _shell.Profile.Looks);
        else if (!wasOpen) opens.Open(journey);
        if (opens != Stage.DeckPanel) return;
        // The one in hand goes back among the others, and it is the first to be seen.
        if (_controls.Card is { } held) Stage.DeckPanel.Show(held);
        _controls.HoldUp(null);
    }

    /// <summary>Shows them everything there is to mend, if they are at a claim stone of theirs, or puts that away again. Otherwise it says where to go.</summary>
    private void TryMend(Guest guest, Journey journey)
    {
        if (Stage.MendPanel.IsOpen || journey.AtStone is not null) Turn(guest, journey, Stage.MendPanel);
        else Say(Home(guest) is null ? "You have no claim stone standing." : "Go to your claim stone to mend what you built.");
    }

    /// <summary>The end of every step: does what the keys say, and hears what came of it.</summary>
    private PlayScreen Finish(Guest guest, Journey journey)
    {
        var mind = _controls.Dial;
        var wasWalking = _controls.IsWalkingShadow || _controls.Card is not null || journey.CardInHand is not null;
        _want = _controls.Read(Stage.View, _draft is not null ? Busy.Typing : Panel is MenuPanel or { IsWhole: true } ? Busy.Away : _talking is not null ? Busy.Talking : Panel is DeckPanel or VendorPanel ? Busy.Flipping : Panel is not null || journey.Opened is not null ? Busy.Choosing : Busy.No, journey, guest.Belt);
        if (_controls.Dial != mind || _controls.IsWalkingShadow) _mindAt = _time;
        guest.Act(_want);
        // A new dimension has fully come into view while walking through shadow. It shows what has changed, and shadow rests until another choice.
        // The step is measured the short way round the ring, so one across the edge of the world still counts as walking.
        var curtain = journey.Curtain;
        if (curtain.IsWhole && !_wasWhole && wasWalking && journey.Here != _realized && Math.Abs(Land.Between(_lastX, journey.Body.X)) < 2) _warpAt = _time;
        if (curtain.IsWhole) _realized = journey.Here;
        _wasWhole = curtain.IsWhole;
        _lastX = journey.Body.X;
        Notice(guest, journey);
        if (_isNew && !Stage.Creator.IsOpen) _lessons.Learn(_want, isInMenu: Panel is MenuPanel);
        if ((_messageLeft -= Journey.Tick) <= 0) _message = null;
        return this;
    }

    public void Draw(double dt, double share)
    {
        var (view, glass, pen) = (Stage.View, Stage.Glass, Stage.Pen);
        if (_sitting.Guest is not { Journey: { } journey, Lands: { } lands } guest)
        {
            Stage.Clear(Pen.Panel);
            glass.Begin();
            pen.Centred(_sitting.Doing, glass.Size.X / 2, glass.Size.Y / 2 - 8, Pen.Ink);
            pen.Batch.End();
            return;
        }

        _frameTime += (dt - _frameTime) * 0.05;
        var you = (_before ?? Stance.Of(journey.Body)).To(Stance.Of(journey.Body), share);
        view.Follow(you, dt);
        Stage.Pictures.Develop(lands, guest.Claims, _time);
        var aim = _controls.Aim is { } a && Near(journey, a) && !_controls.Held.Fights && !_isSnapping ? _controls.Aim : null;
        // Before a claim stone is set down, what it would do can be seen.
        var claim = aim is { } set && _want.Holding == Tile.ClaimStone ? journey.ForeseeClaim(set) : null;
        _sight.Clear();
        foreach (var one in journey.InSight(guest.Others)) _sight.Add(one);
        Stage.Scene.Draw(Stage.Frame, view, new Sights(journey, guest.Claims, lands, _sight, aim,
            journey.Swing < 1 ? (_swingWay, (float)journey.Swing) : null, Ready(guest.Quests, journey),
            _talking is null && journey.Fallen <= 0 ? lands.Town.Beside(journey.Here, journey.Body.X, journey.Body.Feet)?.Trade : null, _time - _hurtAt < 0.14, _time, claim?.Land,
            aim is { } on && !_want.Down && journey.WouldRide(on, _want.Holding), Seen: _sitting.Seen, Heart: guest.Heart,
            Vendor: Stage.VendorPanel.IsOpen || _talking is not null ? null : VendorNear(guest, journey)?.Id, HasNames: _shell.Profile.Shows[Shown.Names], HasKeys: _shell.Profile.Shows[Shown.Keys],
            Flights: [.. guest.Flights], Snares: guest.Snares, You: you));
        if (_isSnapping) Photograph(journey);
        Stage.Show(_time - _warpAt);
        Stage.Scene.DrawTags(glass, pen, view);

        var card = journey.Deck[_controls.Card];
        _saidShown.Clear();
        for (var n = Math.Max(0, _said.Count - 12); n < _said.Count; n++)
        {
            var said = _said[n];
            var fade = _draft is not null ? 1f : (float)Math.Clamp(SaidTime - (_time - said.At), 0, 1);
            if (fade > 0) _saidShown.Add((said.Who, said.Words, fade));
        }
        _gainsShown.Clear();
        for (var n = Math.Max(0, _gains.Count - 8); n < _gains.Count; n++)
        {
            var gain = _gains[n];
            var fade = (float)Math.Clamp((GainTime - (_time - gain.At)) / 0.6, 0, 1);
            if (fade > 0) _gainsShown.Add((gain.What, gain.Count, fade));
        }
        Stage.Hud.Draw(journey, glass, new HudState
        {
            Shows = _shell.Profile.Shows, Mind = (_controls.Dial, (float)Math.Clamp((MindTime - (_time - _mindAt)) / 0.5, 0, 1)), Belt = guest.Belt, Row = _controls.Row, Held = _controls.Held, Place = _controls.PlaceInHand(guest.Belt), Mode = guest.Mode, Panel = Panel, Chest = journey.Opened is null ? null : Stage.ChestPanel, Quests = guest.Quests,
            Card = card, HasArrived = card is { } to && journey.Curtain.IsWhole && journey.Here == to.Dimension, Heart = guest.Heart,
            Flying = _snapped is var (picture, from, at) && (_time - at) / FlyTime is < 1 and var flown ? (picture, glass.Over(view, from), (float)flown) : null,
            Over = glass.Over(view, new Vector2((float)(you.X * Sheet.Unit), (float)((you.Feet - Build.Person.Height) * Sheet.Unit)) - view.From),
            Talk = _talking is { } trade ? Conversation(trade, guest, lands.Town) : null,
            Said = _saidShown,
            Draft = _draft, Waiting = Waiting(guest, journey), CanMend = journey.AtStone is { } mine && Mend.IsAnyOn(mine, lands, guest.Policies, guest.Named, journey.Pack), FelledBy = _felledBy, Where = WhereIs(guest, journey),
            Message = claim is var (outcome, land) ? (Words.Foreseen(outcome, land, guest.Named), 1) : _message is { } words ? (words, (float)Math.Clamp(_messageLeft / 0.6, 0, 1)) : AboutWire(journey, aim) is { } wire ? (wire, 1) : null,
            Gains = _gainsShown,
            Lessons = _isNew && !Stage.Creator.IsOpen ? _lessons.Left : [],
            Speed = $"{1 / _frameTime:0} frames a second. Column {journey.Body.Column}, row {journey.Body.Feet:0}. Put right {guest.Corrections} times.",
        }, Stage.Scene.PaletteAt(journey.Body.Column), dt);
        if (_turned is var (rounds, since) && !Finale.IsDone(_time - since)) Stage.Finale.Draw(glass, rounds, _time - since);
    }

    public void Dispose() => _sitting.Dispose();

    private void Begin(Guest guest)
    {
        _begun = true;
        _isNew = Home(guest) is null && guest.Quests is { Finished: 0, Taken.Count: 0 };
        _healthBefore = guest.Journey!.Health;
        _round = guest.Rounds.Now;
        _wasWhole = guest.Journey.Curtain.IsWhole;
        _realized = guest.Journey.Here;
        _lastX = guest.Journey.Body.X;
        _warpAt = double.NegativeInfinity;
        foreach (var panel in Stage.Panels) panel.Close();
        Stage.Pictures.Open(_sitting.CardsPath);
        Stage.DeckPanel.Show(0);
        var isNobodyYet = guest.Journey.Character.Class == CharacterClass.None;
        if ((_isNew || isNobodyYet || !_sitting.IsKept) && _shell.Profile.Looks is { } usual) guest.Dress(usual);
        if (isNobodyYet && _sitting.IsKept) Stage.Creator.Open(guest.Journey, _shell.Profile.Looks);
    }

    /// <summary>All there is to say of the world they are in.</summary>
    private List<(string Head, string Words)> AboutWorld(Guest guest, Journey journey)
    {
        var (mode, words) = Words.About(guest.Mode).Split(": ", 2) is [var first, var rest] ? (first, rest) : ("Mode", "");
        List<(string, string)> about =
        [
            (mode, $"{char.ToUpperInvariant(words[0])}{words[1..]}"),
            ("Seed", $"{guest.Lands!.Seed}"),
            ("Here", $"{WhereIs(guest, journey)}."),
            ("Darkness", $"{Words.Dread(guest.Lands.Blight)} {Words.Past(guest.Rounds)}"),
        ];
        if (_sitting.Port is not { } port) return about;
        var ending = port == Door.UsualPort ? "" : $":{port}";
        _addresses ??= [.. Door.LocalAddresses().Take(2).Select(a => $"{a}{ending}").DefaultIfEmpty("no network found")];
        about.Add(("Others", $"They can join you at {string.Join(" or ", _addresses)}. From outside your network, your router has to pass on port {port}."));
        return about;
    }

    private string[]? _addresses;

    /// <summary>What sort of place they are in, and whose it is.</summary>
    private static string WhereIs(Guest guest, Journey journey)
    {
        var name = Words.Of(new Card(journey.Here, journey.Body.Column, (int)journey.Body.Feet), guest.Lands!, false);
        var place = $"{char.ToUpperInvariant(name[0])}{name[1..]}";
        if (journey.Ground is { IsCommon: true }) return place;
        var whose = journey.Ground is not { } land ? "nobody's land" : !journey.IsTheirs(land) ? $"{Words.Whose(land)} land" : land.Claims.Count == 1 && land.Of(journey.Name) is not null ? "your land" : "your team's land";
        return $"{place}, {Words.Whereabouts(journey.Here)}, {whose}";
    }

    /// <summary>Somebody they could team up with, who has asked.</summary>
    private static string? Waiting(Guest guest, Journey journey) => guest.Company.FirstOrDefault(p => p.Bond == Bond.AskedYou && !(p.HasTeam && journey.Team.Count > 0)).Name;

    private static string NameOf(Guest guest, Journey journey, Card card) => Words.Of(card, guest.Lands!, IsTheirs(guest, journey, card));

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
    }

    /// <summary>Whatever is open over the land goes, so that something else can.</summary>
    private void PutAway(Guest guest, Journey journey)
    {
        (_talking, _cameFrom) = (null, null);
        Panel?.Close();
        if (journey.Opened is not null) guest.Shut();
    }

    private void Store(Guest guest, Journey journey, Chest chest)
    {
        if (Stage.ChestPanel.Step(_shell.Input, Stage.Glass, journey, chest) is not var (item, count, isOut)) return;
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
        else if (journey.TileAt(spot.X, spot.Row) == Tile.ClaimStone && land is not null && journey.IsTheirs(land)) TryMend(guest, journey);
        else if (journey.CanWork(spot)) guest.Work(spot);
        else if (journey.StoreAt(spot) is not null && land is not null) Say(Words.Shut(land, guest.Mode));
        else if (part.IsGenerator()) Say(Running(journey, spot, part));
        else if (part != Part.Button && !part.IsDetector()) return;
        else if (land is not null && !journey.IsTheirs(land)) Say(Words.Unanswered(land));
        else if (part.IsDetector() && !journey.Character.IsBuilder) Say("Only a builder can change that.");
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
        if (panel is MenuPanel menu)
        {
            var (go, shows) = menu.Step(_shell.Input, Stage.Glass);
            if (shows is { } wanted) _shell.Profile.Remember(wanted);
            if (go is { } row) Go(guest, journey, row);
            return;
        }
        if (journey.Fallen > 0)
        {
            panel.Close();
            return;
        }
        if (panel is VendorPanel vendor)
        {
            var (deal, seal) = vendor.Step(_shell.Input, Stage.Glass, journey);
            if (deal is { } bought) guest.Barter(bought);
            if (seal is { } card) guest.Seal(card);
        }
        else if (panel is Workshop workshop)
        {
            var order = workshop.Step(_shell.Input, Stage.Glass, journey);
            if (order.Upgrade is { } station) guest.Upgrade(station);
            if (order.Make is { } recipe) for (var n = 0; n < order.Times; n++) guest.Make(recipe);
        }
        else if (panel is MendPanel mending)
        {
            if (journey.AtStone is not { } land)
            {
                mending.Close();
                return;
            }
            mending.Know(Mend.On(land, guest.Lands!, guest.Policies, guest.Named, journey.Pack));
            if (mending.Step(_shell.Input, Stage.Glass) is { } mend) guest.Mend(mend.At);
        }
        else if (panel is TeamPanel team)
        {
            var (with, without) = team.Step(_shell.Input, Stage.Glass);
            if (with is not null) guest.TeamUp(with);
            if (without is not null) guest.PartWith(without);
        }
        else if (panel is DeckPanel deck)
        {
            var choice = deck.Step(_shell.Input, Stage.Glass, journey);
            if (choice.Discard is { } gone && journey.Deck[gone] is { } card)
            {
                guest.Discard(gone);
                // Two can be of the very same place.
                if (journey.Deck.All.Count(c => c == card) == 1) Stage.Pictures.Forget(card);
            }
            if (choice.Unseal is { } opened) guest.Unseal(opened);
            if (choice.LayDown is { } down) guest.Drop(down, 1);
            if (choice.Hold is not { } held) return;
            PutAway(guest, journey);
            _controls.HoldUp(held);
        }
        else if (panel is PackPanel pack)
        {
            var (item, count, belt) = pack.Step(_shell.Input, Stage.Glass, journey);
            if (belt is not null) guest.Arrange(belt);
            if (count > 0) guest.Drop(item, count);
        }
        else if (panel is CharacterPanel character)
        {
            var decision = character.Step(_shell.Input, Stage.Glass, journey);
            if (decision.Raise is { } kind) guest.Raise(kind);
            if (!decision.Dress) return;
            panel.Close();
            Stage.Creator.Open(journey);
        }
    }

    /// <summary>To wherever a row of the menu leads.</summary>
    private void Go(Guest guest, Journey journey, MenuRow row)
    {
        PutAway(guest, journey);
        IPanel? opens = row switch
        {
            MenuRow.Pack => Stage.PackPanel, MenuRow.Making => Stage.Workshop, MenuRow.You => Stage.CharacterPanel, MenuRow.Team => Stage.TeamPanel, MenuRow.Cards => Stage.DeckPanel, _ => null,
        };
        _isLeaving = row == MenuRow.Leave;
        if (opens is null || journey.Fallen > 0) return;
        Turn(guest, journey, opens);
        _cameFrom = row;
    }

    /// <summary>Waits for someone to settle on who they are. It hides the world, so anything that hurts them ends it.</summary>
    private void Create(Guest guest, Journey journey)
    {
        var made = Stage.Creator.Step(_shell.Input, Stage.Glass);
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

    /// <summary>The vendor who is close enough to talk to.</summary>
    private static Sighting? VendorNear(Guest guest, Journey journey)
    {
        if (journey.Fallen > 0) return null;
        Sighting? best = null;
        var bestGap = double.MaxValue;
        foreach (var o in guest.Others)
        {
            if (o.Vendor is not { } kind || kind == VendorKind.Appraiser || o.Dimension != journey.Here) continue;
            var gap = Math.Abs(o.X - journey.Body.X);
            if (gap > Town.EarShot || Math.Abs(o.Feet - journey.Body.Feet) > Town.EarShot || gap >= bestGap) continue;
            (best, bestGap) = (o, gap);
        }
        return best;
    }

    private void Converse(Guest guest, Journey journey, Town town)
    {
        if (Panel is { } open && open is not VendorPanel)
        {
            if (_hailed is not null) { _hailed = null; guest.Hail(null); }
            return;
        }
        var beside = journey.Fallen > 0 ? null : town.Beside(journey.Here, journey.Body.X, journey.Body.Feet);
        var vendor = VendorNear(guest, journey);
        if (Stage.VendorPanel.IsOpen)
        {
            if (vendor is null || vendor.Id != _hailed || _shell.Input.Tapped(Keys.V)) Stage.VendorPanel.Close();
            else Stage.VendorPanel.Know(vendor, guest.Stall, town.Covers(vendor.Dimension, (int)Math.Floor(vendor.X)), c => NameOf(guest, journey, c));
        }
        if (!Stage.VendorPanel.IsOpen && _hailed is not null)
        {
            _hailed = null;
            guest.Hail(null);
            return;
        }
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
        if (vendor?.Vendor == VendorKind.Salesman)
        {
            PutAway(guest, journey);
            guest.Insure();
            return;
        }
        // Whoever is nearer, if there are two of them.
        if (vendor is not null && !(beside is not null && Math.Abs(Land.Between(journey.Body.X, beside.X + 0.5)) < Math.Abs(vendor.X - journey.Body.X)))
        {
            PutAway(guest, journey);
            _hailed = vendor.Id;
            guest.Hail(_hailed);
            Stage.VendorPanel.Know(vendor, null, false, c => NameOf(guest, journey, c));
            Stage.VendorPanel.Open(journey);
        }
        else if (beside is not null)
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
        var lore = Words.Lore(guest.Claims.Of(guest.Named) is not null, guest.Lands!.Blight.Share);
        return trade == Trade.Lore
            ? new(who, lore[_lore % lore.Count], [])
            : new(who, Words.Greeting(trade, guest.Quests.Taken.Any(t => t.Quest.From == trade)), guest.Quests.Offers(guest.Lands.Seed, guest.Named, trade));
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
        if (guest.Rounds.Now != _round) (_round, _turned) = (guest.Rounds.Now, (guest.Rounds, _time));
        var told = _told;
        told.Clear();
        while (guest.TryGetNotice(out var notice))
        {
            var words = Words.Of(notice, guest.Named);
            if (notice.Kind is NoticeKind.Spoils or NoticeKind.Traded or NoticeKind.Made && Item.TryRead((ushort)notice.A, out var gained))
            {
                Gain(gained, notice.B);
                Remember("", words);
                // How to use a thing is worth saying, but only once.
                if (notice.Kind == NoticeKind.Made && Words.HowTo(gained) is { } how && _explained.Add(gained)) told.Add(how);
                continue;
            }
            if (notice.Kind == NoticeKind.Fell) _felledBy = words;
            // That is worth more than a line at the bottom, but it can be read again with the rest.
            else if (notice.Kind is NoticeKind.TownTaken or NoticeKind.HeartBeaten) Remember("", words);
            else if (told.LastOrDefault() != words) told.Add(words);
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
                Say("That is for fighting. X puts it away.");
            }
        }
        if (_shell.Input.RightClicked && _want.Holding == Tile.ClaimStone && _want.Place is { } set && journey.Has(Tile.ClaimStone) > 0 && Near(journey, set)
            && guest.Claims.MayBuild(guest.Named, journey.Curtain.At(set.X), set.X) && !journey.TileAt(set.X, set.Row).IsChest() && !journey.CanPlace(set, Tile.ClaimStone)) Say("It needs an open space, on the ground or against a wall.");
        if ((_controls.Held.Item == Item.Cutter ? _shell.Input.LeftClicked : _shell.Input.RightClicked) && _want.Place is { } put && Near(journey, put) && journey.Fallen <= 0
            && guest.Claims.MayBuild(guest.Named, journey.Curtain.At(put.X), put.X) && !journey.CanPlace(put, _want.Holding, _want.Down) && WhyNot(journey, put, _want.Holding) is { } why) Say(why);
        if (_want.Dig is { } hard && journey.Lacks(hard) is var (tool, least)) Say($"Too hard. It takes {Words.Some(new Item(tool, least), 1)} or better{(journey.Pack.Best(tool) >= least ? $", and {least.Asks()} skill to use one" : "")}.");
        if (_shell.Input.LeftClicked && _want.Dig is { } old && Near(journey, old) && journey.TileAt(old.X, old.Row) == Tile.OldStone) Say("Nothing will break that.");
        if (_want.Dig is { } dig && journey.Digging is not null && guest.Claims.At(journey.Curtain.At(dig.X), dig.X) is { } theirs && !journey.IsTheirs(theirs))
            Say($"This is {Words.Whose(theirs)} land. Breaking in is slow.");
        else if (_shell.Input.LeftClicked && _want.Dig is { } stone && Near(journey, stone) && journey.TeammatesStone(stone) is { } mate) Say($"That is {mate.Holder}'s claim stone. Only they can take it up.");
        else if (_shell.Input.LeftClicked && _want.Dig is { } tried && Near(journey, tried) && journey.TileAt(tried.X, tried.Row).DigTime() is not null && guest.Claims.At(journey.Curtain.At(tried.X), tried.X) is { } held && !journey.IsTheirs(held))
            Say(held.IsCommon ? "Nobody may dig up the town." : $"This is {Words.Whose(held)} land.{(IsShutIn(guest, journey) ? " G lets you out." : "")}");
        if (journey.Curtain.HeldByClaim) Say(guest.Lands!.Town.IsNear(journey.Body.Column, Curtain.Reach + 1) && journey.Here == Town.Dimension
            ? "The town holds together. Shadow opens again past its gates." : "Somebody's land is ahead. Shadow opens again on its far side.");
    }

    private void Gain(Item what, int count)
    {
        // More of the same goes with the rest, while that can still be seen.
        var last = _gains.FindIndex(g => g.What == what && _time - g.At < GainTime);
        if (last >= 0)
        {
            count += _gains[last].Count;
            _gains.RemoveAt(last);
        }
        _gains.Add((what, count, _time));
        _gains.RemoveAll(g => _time - g.At > GainTime);
    }

    private static Trade[] Ready(QuestLog quests, Journey journey)
    {
        List<Trade>? ready = null;
        foreach (var t in quests.Taken)
            if (QuestLog.Progress(t.Quest, t.Slain, journey.Pack) >= t.Quest.Count && !(ready?.Contains(t.Quest.From) ?? false))
            {
                if (ready is null) ready = [];
                ready.Add(t.Quest.From);
            }
        return ready?.ToArray() ?? NoReady;
    }

    private static bool Near(Journey journey, Spot s)
    {
        var (dx, dy) = (s.X + 0.5 - journey.Body.X, s.Row + 0.5 - journey.Body.Waist);
        return dx * dx + dy * dy <= Journey.ArmsLength * Journey.ArmsLength;
    }

    private void Say(string words)
    {
        if (_message != words) Remember("", words);
        (_message, _messageLeft) = (words, MessageTime + words.Length * 0.03);
    }

    private void Hear(string who, string words)
    {
        Remember(who, words);
        if (_said.Count >= 12) _said.RemoveAt(0);
        _said.Add((who, words, _time));
    }

    private void Remember(string who, string words)
    {
        if (_log.Count >= Remembered) _log.RemoveAt(0);
        _log.Add((who, words));
    }
}

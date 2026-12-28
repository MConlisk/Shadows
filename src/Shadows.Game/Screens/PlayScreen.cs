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

    private enum Guide { Off, Home, Town }

    private readonly Shell _shell;
    private readonly Sitting _sitting;
    private readonly Controls _controls;
    private readonly List<(string Who, string Words, double At)> _said = [];
    private Intent _want;
    private Guide _guide;
    private string? _message, _draft, _felledBy;
    private double _messageLeft, _time, _hurtAt = -1, _healthBefore = Journey.FullHealth, _frameTime = Journey.Tick;
    private float _swingWay;
    private bool _help, _showSpeed, _begun, _hintedWeapon;
    private Trade? _talking;
    private int _lore;

    private PlayScreen(Shell shell, Sitting sitting) => (_shell, _sitting, _controls) = (shell, sitting, new Controls(shell.Input));

    /// <summary>Sits down to play, or says on the title screen why it couldn't.</summary>
    public static IScreen Open(Shell shell, Func<Sitting> sit)
    {
        try { return new PlayScreen(shell, sit()); }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied) { return new TitleScreen(shell, "That port is already in use on this computer. Try another."); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or SocketException) { return new TitleScreen(shell, e.Message); }
    }

    private Workshop Workshop => _shell.Stage.Workshop;

    public IScreen? Step()
    {
        _time += Journey.Tick;
        _sitting.Hear();
        if (_sitting.Ending is { } ending) return new TitleScreen(_shell, _sitting.Leave() ?? ending);
        if (_sitting.TakeTrouble() is { } trouble) Say(trouble);
        if (_sitting.Guest is not { Journey: { } journey, Lands: { } lands } guest)
            return _shell.Input.Tapped(Keys.Escape) ? new TitleScreen(_shell, _sitting.Leave()) : this;
        if (!_begun) Begin(guest);

        if (_draft is not null) Type(guest);
        else if (_shell.Input.Tapped(Keys.Escape))
        {
            if (_talking is null && !Workshop.IsOpen && journey.Opened is null) return new TitleScreen(_shell, _sitting.Leave());
            PutAway(guest, journey);
        }
        else
        {
            if (journey.Opened is { } chest) Store(guest, journey, chest);
            else if (Workshop.IsOpen) Craft(guest, journey);
            else if (_shell.Input.Tapped(Keys.Enter)) _draft = "";
            else if (_shell.Input.RightClicked) TryOpen(guest, journey, _shell.Stage.View.SpotAt(_shell.Input.Mouse));
            if (_shell.Input.Tapped(Keys.T) && journey.Fallen <= 0)
            {
                var isOpen = Workshop.IsOpen;
                PutAway(guest, journey);
                if (!isOpen) Workshop.Open(journey);
            }
            if (_shell.Input.Tapped(Keys.G) && IsShutIn(guest, journey)) guest.AskOut();
            if (_shell.Input.Tapped(Keys.H)) _help = !_help;
            if (_shell.Input.Tapped(Keys.F3)) _showSpeed = !_showSpeed;
            if (_shell.Input.Tapped(Keys.B)) TurnGuide(guest);
            Converse(guest, journey, lands.Town);
        }

        _want = _controls.Read(_shell.Stage.View, _draft is not null ? Busy.Typing : _talking is not null ? Busy.Talking : Workshop.IsOpen || journey.Opened is not null ? Busy.Choosing : Busy.No, journey);
        guest.Act(_want);
        Notice(guest, journey);
        if ((_messageLeft -= Journey.Tick) <= 0) _message = null;
        return this;
    }

    public void Draw(double dt)
    {
        var (view, pen) = (_shell.Stage.View, _shell.Stage.Pen);
        if (_sitting.Guest is not { Journey: { } journey, Lands: { } lands } guest)
        {
            pen.Batch.GraphicsDevice.SetRenderTarget(_shell.Stage.Frame);
            pen.Batch.GraphicsDevice.Clear(Pen.Panel);
            pen.Batch.Begin(samplerState: Microsoft.Xna.Framework.Graphics.SamplerState.PointClamp);
            pen.Centred(_sitting.Doing, view.Size.X / 2, view.Size.Y / 2 - 8, Pen.Ink);
            pen.Batch.End();
            return;
        }

        _frameTime += (dt - _frameTime) * 0.05;
        view.Follow(journey.Body, dt);
        var aim = _controls.Aim is { } a && Near(journey, a) && !_controls.Held.Fights ? _controls.Aim : null;
        _shell.Stage.Scene.Draw(_shell.Stage.Frame, view, new Sights(journey, guest.Claims, lands.Town, [.. journey.InSight(guest.Others)], aim,
            journey.Swing < 1 ? (_swingWay, (float)journey.Swing) : null, Ready(guest.Quests, journey),
            _talking is null && journey.Fallen <= 0 ? lands.Town.Beside(journey.Here, journey.Body.X, journey.Body.Feet)?.Trade : null, _time - _hurtAt < 0.14, _time));

        var home = guest.Claims.Of(guest.Named);
        _shell.Stage.Hud.Draw(journey, view, new HudState
        {
            Dial = _controls.Dial, Turning = _want.Turning, Belt = _controls.Belt, Held = _controls.At(_controls.Held), Mode = guest.Mode, Workshop = Workshop.IsOpen ? Workshop : null, Chest = journey.Opened is null ? null : _shell.Stage.ChestPanel, Quests = guest.Quests,
            Goal = _guide switch
            {
                Guide.Home when home is not null => new Goal("Home", home.Dimension, home.X),
                Guide.Town => new Goal("Town", Town.Dimension, lands.Town.Middle),
                _ => null,
            },
            Talk = _talking is { } trade ? Conversation(trade, guest, lands.Town) : null,
            Said = [.. _said.TakeLast(12).Select(s => (s.Who, s.Words, _draft is not null ? 1f : (float)Math.Clamp(SaidTime - (_time - s.At), 0, 1))).Where(s => s.Item3 > 0)],
            Draft = _draft, Message = _message, FelledBy = _felledBy, Help = _help,
            Speed = _showSpeed ? $"{1 / _frameTime:0} frames a second. Column {journey.Body.Column}, row {journey.Body.Feet:0}. Put right {guest.Corrections} times." : null,
        }, _shell.Stage.Scene.PaletteOf, dt);
    }

    public void Dispose() => _sitting.Dispose();

    private void Begin(Guest guest)
    {
        _begun = true;
        var home = guest.Claims.Of(guest.Named);
        _help = home is null && guest.Quests is { Finished: 0, Taken.Count: 0 };
        _guide = home is null ? Guide.Off : Guide.Home;
        _healthBefore = guest.Journey!.Health;
        Workshop.Close();
        Hear("", Words.About(guest.Mode));
        if (_sitting.Port is not { } port) return;
        var ending = port == Door.UsualPort ? "" : $":{port}";
        Hear("", $"Others can join you. On this network: {string.Join(" or ", Door.LocalAddresses().Take(2).Select(a => a + ending).DefaultIfEmpty("no network found"))}");
        Hear("", $"From anywhere else, your router has to pass port {port} on to this computer.");
    }

    /// <summary>Whatever is open over the land goes, so that something else can.</summary>
    private void PutAway(Guest guest, Journey journey)
    {
        (_talking, _help) = (null, false);
        Workshop.Close();
        if (journey.Opened is not null) guest.Shut();
    }

    private void Store(Guest guest, Journey journey, Chest chest)
    {
        if (_shell.Stage.ChestPanel.Step(_shell.Input, _shell.Stage.View, journey, chest) is not var (item, count, isOut)) return;
        if (isOut) guest.TakeOut(item, count);
        else guest.PutIn(item, count);
    }

    /// <summary>Opens a chest that was clicked on, or says why it won't.</summary>
    private void TryOpen(Guest guest, Journey journey, Spot spot)
    {
        if (!Near(journey, spot) || !journey.TileAt(spot.X, spot.Row).IsChest()) return;
        if (journey.CanOpen(spot))
        {
            PutAway(guest, journey);
            guest.Open(spot);
        }
        else if (journey.Fallen <= 0 && guest.Claims.At(journey.Curtain.At(spot.X), spot.X) is { } land) Say(Words.Shut(land.Holder, guest.Mode));
    }

    private void Craft(Guest guest, Journey journey)
    {
        if (journey.Fallen > 0)
        {
            Workshop.Close();
            return;
        }
        var order = Workshop.Step(_shell.Input, _shell.Stage.View, journey);
        if (order.Upgrade is { } station) guest.Upgrade(station);
        if (order.Make is { } recipe) for (var n = 0; n < order.Times; n++) guest.Make(recipe);
    }

    /// <summary>On someone's land in a world where nothing there can be broken.</summary>
    private static bool IsShutIn(Guest guest, Journey journey) => guest.Mode == Mode.Normal && journey.Ground is { IsCommon: false } claim && claim.Holder != guest.Named;

    private void TurnGuide(Guest guest)
    {
        _guide = _guide switch { Guide.Off when guest.Claims.Of(guest.Named) is not null => Guide.Home, Guide.Off or Guide.Home => Guide.Town, _ => Guide.Off };
        Say(_guide switch { Guide.Home => "The numbers under the dials lead home.", Guide.Town => "The numbers under the dials lead to town.", _ => "The way is hidden." });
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
        else if (journey.ChestNear() is { } spot) TryOpen(guest, journey, spot);
    }

    private Conversation Conversation(Trade trade, Guest guest, Town town)
    {
        var who = town.Villagers.First(v => v.Trade == trade);
        var lore = Words.Lore(guest.Claims.Of(guest.Named) is not null);
        return trade == Trade.Lore
            ? new(who, lore[_lore % lore.Count], [])
            : new(who, Words.Greeting(trade, guest.Quests.Taken.Any(t => t.Quest.From == trade)), guest.Quests.Offers(guest.Named, trade));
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
            if (notice.Kind == NoticeKind.Fell) _felledBy = Words.Of(notice);
            else if (told.LastOrDefault() != Words.Of(notice)) told.Add(Words.Of(notice));
            if (notice.Kind == NoticeKind.Claimed) _guide = Guide.Home;
        }
        if (told.Count > 0) Say(string.Join(' ', told));
        if (journey.Health < _healthBefore) _hurtAt = _time;
        _healthBefore = journey.Health;
        if (journey.Swung is { } at)
        {
            _swingWay = MathF.Atan2((float)(at.Row + 0.5 - journey.Body.Waist), (float)(at.X + 0.5 - journey.Body.X));
            if (!_hintedWeapon && journey.CanDig(at) && journey.Swung == _controls.Aim && !guest.Others.Any(o => Math.Abs(o.X - journey.Body.X) < 12))
            {
                _hintedWeapon = true;
                Say("That is for fighting. Press X to put it away and dig.");
            }
        }
        if (_shell.Input.RightClicked && _want.Holding == Tile.ClaimStone && _want.Place is { } set && journey.Has(Tile.ClaimStone) > 0 && Near(journey, set)
            && guest.Claims.MayBuild(guest.Named, journey.Curtain.At(set.X), set.X) && !journey.TileAt(set.X, set.Row).IsChest() && !journey.CanPlace(set, Tile.ClaimStone)) Say("Set your claim stone in an open space, on the ground or against a wall.");
        if (_want.Dig is { } hard && journey.Lacks(hard) is var (tool, least)) Say($"That is too hard. It takes {Words.Some(new Item(tool, least), 1)} or better.");
        if (_want.Dig is { } dig && journey.Digging is not null && guest.Claims.At(journey.Curtain.At(dig.X), dig.X) is { } theirs && theirs.Holder != guest.Named)
            Say($"This is {theirs.Holder}'s land. You can break in, but it is slow, and you can't build here.");
        else if (_shell.Input.LeftClicked && _want.Dig is { } tried && Near(journey, tried) && journey.TileAt(tried.X, tried.Row).DigTime() is not null && guest.Claims.At(journey.Curtain.At(tried.X), tried.X) is { } held && held.Holder != guest.Named)
            Say(held.IsCommon ? "Nobody may dig up the town." : $"This is {held.Holder}'s land, and their claim stone protects it.{(IsShutIn(guest, journey) ? " Press G to be let out." : "")}");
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

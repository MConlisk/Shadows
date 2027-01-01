using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net;

public enum GuestState { Entering, Inside, Gone }

/// <summary>
/// One player's end of a link, and their copy of the world near them.
///
/// The host decides everything, but waiting for it before moving would feel like wading. So a guest works out their own
/// steps at once and remembers them. When word comes back of where the host has them, the two nearly always
/// agree and nothing happens. When they don't, the host is right: the guest is put there, and takes the steps since then again.
/// </summary>
public sealed class Guest : IDisposable
{
    private readonly ILink _link;
    private readonly Identity _me;
    private readonly string _name, _password;
    private readonly Queue<(uint Tick, Intent Want, BodyState Body, ulong Curtain)> _steps = new();
    private readonly List<Intent> _unsent = [];
    private readonly Dictionary<(Sort Sort, int Id), Shown> _others = [];

    /// <summary>People, beasts, bundles and vendors are each counted by themselves.</summary>
    private enum Sort { Person, Beast, Bundle, Vendor }

    private readonly Queue<Notice> _notices = new();
    private readonly Queue<(string Who, string Words)> _said = new();
    private Curtain? _asTold;
    /// <summary>The last thing we and the host agreed on.</summary>
    private (uint Tick, BodyState Body, ulong Curtain) _agreed;
    private uint _tick;
    /// <summary>They mean to have a chest open. Word of one they have just shut may still be on its way.</summary>
    private bool _opening;
    private int _beat = 1;

    /// <summary>
    /// Someone sliding from where they were last seen to where they are now said to be. For whoever is riding on something
    /// both are counted from that, since it is drawn where it is by now and not where they were last seen on it.
    /// </summary>
    private sealed class Shown(Sighting to, (double X, double Row) on)
    {
        public Sighting Who { get; private set; } = to;
        private (double X, double Feet) From { get; set; } = (to.X - on.X, to.Feet - on.Row);
        private (double X, double Feet) To { get; set; } = (to.X - on.X, to.Feet - on.Row);
        public double Share { get; set; } = 1;

        /// <param name="on">Where whatever they ride is now, or nowhere in particular if they ride nothing.</param>
        public (double X, double Feet) At((double X, double Row) on) => (on.X + From.X + (To.X - From.X) * Share, on.Row + From.Feet + (To.Feet - From.Feet) * Share);

        /// <param name="off">Where whatever they rode until now was drawn last.</param>
        /// <param name="on">Where whatever they ride now was drawn last.</param>
        /// <param name="told">And where the host had that when it saw them on it.</param>
        public void Move(Sighting to, (double X, double Row) off, (double X, double Row) on, (double X, double Row) told)
        {
            var (x, feet) = At(off);
            var next = (X: to.X - told.X, Feet: to.Feet - told.Row);
            // Too far to have walked: they went another way, and shouldn't be drawn flying there.
            From = Math.Abs(to.X - Who.X) + Math.Abs(to.Feet - Who.Feet) > 12 ? next : (x - on.X, feet - on.Row);
            (Who, To, Share) = (to, next, 0);
        }
    }

    public Guest(ILink link, Identity me, string name, string? password = null) => (_link, _me, _name, _password) = (link, me, name, password ?? "");

    public GuestState State { get; private set; }
    /// <summary>Why you are no longer there, once you aren't.</summary>
    public string? Parting { get; private set; }
    /// <summary>How often the darkness has come to this world, and what came of it.</summary>
    public Rounds Rounds { get; private set; }
    /// <summary>What the vendor you are talking to has. Null until they have answered, and once there is nobody to talk to.</summary>
    public Stall? Stall { get; private set; }
    /// <summary>You mean to be talking to somebody. Word of one you have just turned from may still be on its way.</summary>
    private int? _hailing;
    /// <summary>What is on the sealed cards you have, and on those in the chest you have open.</summary>
    public SealedBook Sealed { get; } = new();
    /// <summary>What is on the insurance cards you have, and on those in the chest you have open.</summary>
    public PolicyBook Policies { get; } = new();
    public ClaimBook Claims { get; } = new();
    /// <summary>Your team, and whoever else is here.</summary>
    public IReadOnlyList<Person> Company { get; private set; } = [];
    public Mode Mode => Claims.Mode;
    public QuestLog Quests { get; } = new();
    /// <summary>What you keep to hand.</summary>
    public Belt Belt => _keeper.Belt;
    private BeltKeeper _keeper = new();
    /// <summary>As the host has it.</summary>
    private Belt _beltKept = Belt.Empty;
    public Lands? Lands { get; private set; }
    private Machinery? _machinery;
    /// <summary>The changes to the world you have been told of.</summary>
    internal EditBook? Edits { get; private set; }
    /// <summary>Null until the host has said where you are.</summary>
    public Journey? Journey { get; private set; }
    /// <summary>Times the host has had to put you right. For tests, and for wondering about a bad connection.</summary>
    public int Corrections { get; private set; }

    public bool TryGetNotice(out Notice notice) => _notices.TryDequeue(out notice!);
    public bool TryGetSaying(out (string Who, string Words) said) => _said.TryDequeue(out said);

    /// <summary>The heart of the darkness where it should be drawn, if it is near.</summary>
    public Heart? Heart => _heart is { } heart ? heart with { X = _heartFrom.X + (heart.X - _heartFrom.X) * _heartShare, Row = _heartFrom.Row + (heart.Row - _heartFrom.Row) * _heartShare } : null;
    private Heart? _heart;
    private (double X, double Row) _heartFrom;
    private double _heartShare = 1;

    /// <summary>Everyone and everything else, each where they should be drawn.</summary>
    public IEnumerable<Sighting> Others => _others.Values.Select(o => o.At(PlaceOf(o.Who.Rides)) is var (x, feet) ? o.Who with { X = x, Feet = feet } : o.Who);

    /// <summary>Everything in the air where it should be drawn, on the same lap of the world as you: further on the way it was going when it was last told of.</summary>
    public IEnumerable<Flight> Flights => _flights.Select(f => f with { X = f.X + f.SpeedX * _sinceTold, Row = f.Row + f.SpeedY * _sinceTold });
    private IReadOnlyList<Flight> _flights = [];
    private double _sinceTold;

    /// <summary>Every trap near you that is at anything.</summary>
    public IReadOnlyList<Snare> Snares { get; private set; } = [];

    /// <summary>Hears whatever has arrived.</summary>
    public void Hear()
    {
        if (State == GuestState.Gone) return;
        try
        {
            while (_link.TryReceive(out var message))
            {
                Take(Wire.ReadTell(message));
                if (State == GuestState.Gone) return;
            }
        }
        catch (InvalidDataException e) { End($"The host sent something this game can't read. {e.Message}"); }
        if (!_link.IsOpen) End(_link.Ending ?? "The connection was lost.");
    }

    /// <summary>One tick of doing what the player wants.</summary>
    public void Act(Intent want)
    {
        if (State != GuestState.Inside || Journey is not { } journey) return;
        want = Wire.AsSent(want);
        journey.Foresee(want, Journey.Tick);
        _machinery!.Step([journey.AsPassenger], Journey.Tick, isGuess: true);
        _steps.Enqueue((++_tick, want, journey.Body.State, journey.Curtain.Fingerprint));
        _unsent.Add(want);
        _keeper.Look(journey.Pack, journey.Character, want.Holding);
        if (!_beltKept.Equals(Belt)) Say(new Ask.Arrange(_beltKept = Belt));
        if (_unsent.Count >= (_beat == 1 ? 1 : 2))
        {
            Say(new Ask.Act(_tick - (uint)_unsent.Count + 1, [.. _unsent]));
            _unsent.Clear();
        }
        // A tick slower than word comes, so that word arriving a little early or late doesn't show.
        foreach (var other in _others.Values) other.Share = Math.Min(1, other.Share + 1.0 / (_beat + 1));
        _heartShare = Math.Min(1, _heartShare + 1.0 / (_beat + 1));
        _sinceTold += Journey.Tick;
    }

    public void Talk(Trade to) => Say(new Ask.Talk(to));
    public void Take(Trade from, int which) => Say(new Ask.Take(from, which));
    public void GiveUp(int which) => Say(new Ask.GiveUp(which));
    public void Make(Recipe recipe) => Say(new Ask.Make(Craft.All.IndexOf(recipe)));
    public void Upgrade(Station station) => Say(new Ask.Upgrade(station));
    public void AskOut() => Say(new Ask.ShowOut());
    public void PutIn(Item item, int count) => Say(new Ask.PutIn(item, count));
    public void TakeOut(Item item, int count) => Say(new Ask.TakeOut(item, count));

    public void Choose(CharacterClass who) => Say(new Ask.Choose(who));
    public void Raise(AttributeKind kind) => Say(new Ask.Raise(kind));
    public void Drop(Item item, int count) => Say(new Ask.Drop(item, count));
    public void PickUp() => Say(new Ask.PickUp());
    public void Dress(Looks looks) => Say(new Ask.Dress(looks));
    public void TeamUp(string with) => Say(new Ask.TeamUp(with));
    public void PartWith(string who) => Say(new Ask.PartWith(who));
    public void Work(Spot at) => Say(new Ask.Work(at));
    public void Snap() => Say(new Ask.Snap());
    public void Discard(int which) => Say(new Ask.Discard(which));
    public void Barter(int which) => Say(new Ask.Barter(which));
    public void Seal(int which) => Say(new Ask.Seal(which));
    public void Unseal(Item item) => Say(new Ask.Unseal(item));
    /// <summary>Asks for something on your land to be put right. It has to be one of <see cref="Mend.On"/>.</summary>
    public void Mend(Spot at) => Say(new Ask.Mend(at));
    /// <summary>Pays the insurance salesman here for what was appraised.</summary>
    public void Insure() => Say(new Ask.Insure());

    /// <summary>Starts to talk to a vendor, or stops. What they have to say is <see cref="Stall"/>.</summary>
    public void Hail(int? visit)
    {
        if (_hailing == visit) return;
        (_hailing, Stall) = (visit, null);
        Say(new Ask.Hail(visit));
    }

    /// <summary>Has what you use where you want it. That is for nobody else to decide, so it is so at once.</summary>
    public void Arrange(Belt belt) => _keeper.Arrange(belt);

    /// <summary>Asks to see in a chest. It is open once <see cref="Journey.Opened"/> says so.</summary>
    public void Open(Spot at)
    {
        _opening = true;
        Say(new Ask.Open(at));
    }

    public void Shut()
    {
        _opening = false;
        Journey?.Correct(opened: null);
        Say(new Ask.Shut());
    }

    public void Speak(string words) => Say(new Ask.Say(words));

    public void Dispose()
    {
        End("You left.");
        _link.Dispose();
    }

    private void Say(Ask ask) => _link.Send(Wire.Write(ask));

    private void End(string why)
    {
        if (State == GuestState.Gone) return;
        (State, Parting) = (GuestState.Gone, why);
        _link.Close(why);
    }

    private void Take(Tell tell)
    {
        switch (tell)
        {
            case Tell.Hello m: Enter(m); break;
            case Tell.Refused m: End(Short(m.Why)); break;
            case Tell.Welcome m when State == GuestState.Entering && Lands is null:
                Edits = new EditBook();
                Claims.Mode = m.Mode;
                Lands = new Lands(new Land(m.Seed), Edits, Claims);
                _machinery = new Machinery(Lands, Claims);
                (World, Named, _beat) = (m.World, m.Name, m.Beat);
                break;
            case Tell.Page m: Demand(Lands?.TryLoad(m.Id, m.Changes) == true); break;
            case Tell.Forget m:
                Lands?.Unload(m.Id);
                foreach (var claim in Claims.All.Where(c => c.Dimension == m.Id && !Claims.Teams.AreTogether(c.Holder, Named)).ToArray()) Claims.Remove(claim.Holder);
                break;
            case Tell.Edit m: Lands?.Change(m.Id, m.X, m.Row, m.Tile); break;
            case Tell.Fit m: Lands?.Fit(m.Id, m.X, m.Row, m.Fitting); break;
            case Tell.MachinesAre m: foreach (var machine in m.Machines) Lands?.Put(machine); break;
            case Tell.MachineGone m: Lands?.Remove(m.Number); break;
            case Tell.LandIs m:
                foreach (var claim in m.Land.Claims) Claims.Remove(claim.Holder);
                Demand(Claims.Restore(m.Land));
                break;
            case Tell.ClaimGone m: Claims.Remove(m.Holder); break;
            case Tell.CompanyIs m:
                Company = m.People;
                Demand(Claims.Teams.Replace([.. m.People.Where(p => p.Bond is Bond.You or Bond.Teammate).Select(p => p.Name)]));
                break;
            case Tell.Moment m: Settle(m); break;
            case Tell.BeltIs m when Journey is null: _keeper = new BeltKeeper(_beltKept = m.Belt); break;
            case Tell.DeckIs m: _cards = m.Taken; Journey?.Deck.Restore(m.Taken); break;
            case Tell.BlightIs m when Lands is not null: Lands.Blight.State = m.Blight; break;
            case Tell.HoldsFell m: foreach (var hold in m.Holds) Lands?.Sites.Fall(hold); break;
            case Tell.RoundsAre m: Rounds = m.Rounds with { By = Short(m.Rounds.By ?? "") }; break;
            // None is only news if they were the ones talked to, and have gone.
            case Tell.StallIs m when m.Stall?.Visit == _hailing || (m.Stall is null && Stall is not null): (Stall, _hailing) = (m.Stall, m.Stall?.Visit); break;
            case Tell.SealedIs m: Demand(Sealed.Restore(m.Number, m.On)); break;
            case Tell.PolicyIs m: Demand(Policies.Restore(m.Number, m.On)); break;
            case Tell.PackIs m: _pack = m.Pack; Journey?.Pack.Replace(m.Pack); break;
            case Tell.CharacterIs m: Demand(_character.TryRestore(m.Character)); break;
            case Tell.ChestIs m when _opening: Journey?.Correct(m.Chest); break;
            case Tell.QuestsAre m: Demand(Quests.Restore(m.Finished, m.Quests)); break;
            case Tell.Told m: _notices.Enqueue(m.Notice); break;
            case Tell.Said m: _said.Enqueue((Short(m.Who), Short(m.Words))); break;
        }
    }

    /// <summary>Which of all the worlds there are this is.</summary>
    public ulong World { get; private set; }
    /// <summary>What the host calls you.</summary>
    public string Named { get; private set; } = "";
    private IReadOnlyCollection<(Item Item, int Count)> _pack = [];
    private IReadOnlyList<Card> _cards = [];
    private readonly Character _character = new();

    private void Enter(Tell.Hello hello)
    {
        if (hello.Protocol != Wire.Protocol || hello.Land != Land.Version)
        {
            End(hello.Protocol < Wire.Protocol || hello.Land < Land.Version ? "This host is older than your game. Its owner needs to update it." : "Your game is older than this host. Update it to join.");
            return;
        }
        if (hello.Password && _password.Length == 0)
        {
            End("This host asks for a password.");
            return;
        }
        Say(new Ask.Enter(Wire.Protocol, _name, _me.PublicKey, _me.Sign(hello.Nonce, _link.Binding.Span, _name),
            hello.Password ? Identity.ProvePassword(_password, hello.Nonce, _link.Binding.Span) : []));
    }

    private void Settle(Tell.Moment m)
    {
        if (Lands is null) return;
        if (Journey is not { } journey)
        {
            Journey = journey = new Journey(Named, Lands, Claims, m.Curtain.Heading, m.Body.X, m.Body.Feet, new Pack(), character: _character);
            journey.Pack.Replace(_pack);
            journey.Deck.Restore(_cards);
            _asTold = new Curtain(m.Curtain.Heading, m.Curtain.Centre, Claims);
            State = GuestState.Inside;
        }
        journey.Correct(m.Health, m.Fallen);
        Follow(m.Heart, journey);
        (_flights, Snares, _sinceTold) = ([.. m.Flights.Select(f => f with { X = journey.Body.X + Land.Between(journey.Body.X, f.X) })], m.Snares, 0);

        while (_steps.Count > 0 && _steps.Peek().Tick < m.Upto) _steps.Dequeue();
        _asTold!.State = m.Curtain;
        if (_steps.Count > 0 && _steps.Peek().Tick == m.Upto && _steps.Dequeue() is var then) _agreed = (then.Tick, then.Body, then.Curtain);
        var told = (m.Upto, m.Body, _asTold.Fingerprint);
        // Whoever is seen riding is so far from where it was then, and it is somewhere else by the time they are drawn.
        var drawn = _others.Values.Select(o => o.Who.Rides).Concat(m.Others.Select(o => o.Rides)).Distinct().ToDictionary(n => n, PlaceOf);
        foreach (var (number, motion) in m.Moving) if (Lands.Machines[number] is { } machine) Lands.Move(machine, motion);
        var held = m.Others.Select(o => o.Rides).Distinct().ToDictionary(n => n, PlaceOf);
        // What is on the move is taken back to where the host had it as well, or it would carry them somewhere else this time.
        if (_agreed != told || m.Moving.Count > 0)
        {
            if (_tick > 0 && _agreed != told) Corrections++;
            _agreed = told;
            journey.Correct(m.Body, m.Curtain);
            var since = _steps.ToArray();
            _steps.Clear();
            foreach (var step in since)
            {
                journey.Retrace(step.Want, Journey.Tick);
                _machinery!.Step([journey.AsPassenger], Journey.Tick, isGuess: true);
                _steps.Enqueue((step.Tick, step.Want, journey.Body.State, journey.Curtain.Fingerprint));
            }
        }

        var seen = new HashSet<(Sort, int)>();
        foreach (var other in m.Others)
        {
            var key = (other.IsBundle ? Sort.Bundle : other.Vendor is not null ? Sort.Vendor : other.Kind is null ? Sort.Person : Sort.Beast, other.Id);
            seen.Add(key);
            // Said as a place on the ring; wanted on the same lap of it as you.
            var near = other with { X = journey.Body.X + Land.Between(journey.Body.X, other.X) };
            if (_others.TryGetValue(key, out var shown)) shown.Move(near, drawn[shown.Who.Rides], drawn[other.Rides], held[other.Rides]);
            else _others[key] = new Shown(near, held[other.Rides]);
        }
        foreach (var key in _others.Keys.Where(k => !seen.Contains(k)).ToArray()) _others.Remove(key);
    }

    /// <summary>Has the heart of the darkness slide from where it is drawn to where it is now said to be, on the same lap of the world as you.</summary>
    private void Follow(Heart? told, Journey journey)
    {
        var drawn = Heart;
        _heart = told is null ? null : told with { X = journey.Body.X + Land.Between(journey.Body.X, told.X) };
        if (_heart is not { } heart) return;
        var isNew = drawn is null || Math.Abs(drawn.X - heart.X) > 12;
        (_heartFrom, _heartShare) = isNew ? ((heart.X, heart.Row), 1) : ((drawn!.X, drawn.Row), 0);
    }

    /// <summary>Where something that moves is at this moment, on the same lap of the world as you, or nowhere in particular if it is nothing you know of.</summary>
    private (double X, double Row) PlaceOf(int number)
    {
        if (number == 0 || Lands?.Machines[number] is not { RunsOnTrack: true } machine || Journey is not { } journey) return default;
        var (x, row) = machine.PlaceOf((0, 0), Lands.LayoutOf(machine.Dimension));
        return (journey.Body.X + Land.Between(journey.Body.X, x), row);
    }

    /// <summary>A host can say anything, but not at any length.</summary>
    private static string Short(string words) => words.Length <= 2 * Wire.LongestSaying ? words : words[..(2 * Wire.LongestSaying)];

    private static void Demand(bool sound)
    {
        if (!sound) throw new InvalidDataException("It doesn't add up.");
    }
}

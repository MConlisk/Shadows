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

    /// <summary>People, beasts and bundles are each counted from one.</summary>
    private enum Sort { Person, Beast, Bundle }

    private readonly Queue<Notice> _notices = new();
    private readonly Queue<(string Who, string Words)> _said = new();
    private Curtain? _asTold;
    /// <summary>The last thing we and the host agreed on.</summary>
    private (uint Tick, BodyState Body, ulong Curtain) _agreed;
    private uint _tick;
    /// <summary>They mean to have a chest open. Word of one they have just shut may still be on its way.</summary>
    private bool _opening;
    private int _beat = 1;

    /// <summary>Someone sliding from where they were last seen to where they are now said to be.</summary>
    private sealed class Shown(Sighting to)
    {
        public Sighting To { get; private set; } = to;
        public (double X, double Feet) From { get; private set; } = (to.X, to.Feet);
        public double Share { get; set; } = 1;
        public (double X, double Feet) At => (From.X + (To.X - From.X) * Share, From.Feet + (To.Feet - From.Feet) * Share);

        public void Move(Sighting to)
        {
            // Too far to have walked: they went another way, and shouldn't be drawn flying there.
            From = Math.Abs(to.X - To.X) + Math.Abs(to.Feet - To.Feet) > 12 ? (to.X, to.Feet) : At;
            (To, Share) = (to, 0);
        }
    }

    public Guest(ILink link, Identity me, string name, string? password = null) => (_link, _me, _name, _password) = (link, me, name, password ?? "");

    public GuestState State { get; private set; }
    /// <summary>Why it is over, once it is.</summary>
    public string? Ending { get; private set; }
    public ClaimBook Claims { get; } = new();
    /// <summary>Your team, and whoever else is here.</summary>
    public IReadOnlyList<Person> Company { get; private set; } = [];
    public Mode Mode => Claims.Mode;
    public QuestLog Quests { get; } = new();
    public Lands? Lands { get; private set; }
    /// <summary>The changes to the world you have been told of.</summary>
    internal EditBook? Edits { get; private set; }
    /// <summary>Null until the host has said where you are.</summary>
    public Journey? Journey { get; private set; }
    /// <summary>Times the host has had to put you right. For tests, and for wondering about a bad connection.</summary>
    public int Corrections { get; private set; }

    public bool TryGetNotice(out Notice notice) => _notices.TryDequeue(out notice!);
    public bool TryGetSaying(out (string Who, string Words) said) => _said.TryDequeue(out said);

    /// <summary>Everyone and everything else, each where they should be drawn.</summary>
    public IEnumerable<Sighting> Others => _others.Values.Select(o => o.To with { X = o.At.X, Feet = o.At.Feet });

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
        _steps.Enqueue((++_tick, want, journey.Body.State, journey.Curtain.Fingerprint));
        _unsent.Add(want);
        if (_unsent.Count >= (_beat == 1 ? 1 : 2))
        {
            Say(new Ask.Act(_tick - (uint)_unsent.Count + 1, [.. _unsent]));
            _unsent.Clear();
        }
        // A tick slower than word comes, so that word arriving a little early or late doesn't show.
        foreach (var other in _others.Values) other.Share = Math.Min(1, other.Share + 1.0 / (_beat + 1));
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
        (State, Ending) = (GuestState.Gone, why);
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
                (Named, _beat) = (m.Name, m.Beat);
                break;
            case Tell.Page m: Demand(Lands?.TryLoad(m.Id, m.Changes) == true); break;
            case Tell.Forget m:
                Lands?.Unload(m.Id);
                foreach (var claim in Claims.All.Where(c => c.Dimension == m.Id && !Claims.Teams.AreTogether(c.Holder, Named)).ToArray()) Claims.Remove(claim.Holder);
                break;
            case Tell.Edit m: Lands?.Change(m.Id, m.X, m.Row, m.Tile); break;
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
            case Tell.PackIs m: _pack = m.Pack; Journey?.Pack.Replace(m.Pack); break;
            case Tell.CharacterIs m: Demand(_character.TryRestore(m.Character)); break;
            case Tell.ChestIs m when _opening: Journey?.Correct(m.Chest); break;
            case Tell.QuestsAre m: Demand(Quests.Restore(m.Finished, m.Quests)); break;
            case Tell.Told m: _notices.Enqueue(m.Notice); break;
            case Tell.Said m: _said.Enqueue((Short(m.Who), Short(m.Words))); break;
        }
    }

    /// <summary>What the host calls you.</summary>
    public string Named { get; private set; } = "";
    private IReadOnlyCollection<(Item Item, int Count)> _pack = [];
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
            _asTold = new Curtain(m.Curtain.Heading, m.Curtain.Centre, Claims);
            State = GuestState.Inside;
        }
        journey.Correct(m.Health, m.Fallen);

        while (_steps.Count > 0 && _steps.Peek().Tick < m.Upto) _steps.Dequeue();
        _asTold!.State = m.Curtain;
        if (_steps.Count > 0 && _steps.Peek().Tick == m.Upto && _steps.Dequeue() is var then) _agreed = (then.Tick, then.Body, then.Curtain);
        var told = (m.Upto, m.Body, _asTold.Fingerprint);
        if (_agreed != told)
        {
            if (_tick > 0) Corrections++;
            _agreed = told;
            journey.Correct(m.Body, m.Curtain);
            var since = _steps.ToArray();
            _steps.Clear();
            foreach (var step in since)
            {
                journey.Retrace(step.Want, Journey.Tick);
                _steps.Enqueue((step.Tick, step.Want, journey.Body.State, journey.Curtain.Fingerprint));
            }
        }

        var seen = new HashSet<(Sort, int)>();
        foreach (var other in m.Others)
        {
            var key = (other.IsBundle ? Sort.Bundle : other.Kind is null ? Sort.Person : Sort.Beast, other.Id);
            seen.Add(key);
            // Said as a place on the ring; wanted on the same lap of it as you.
            var near = other with { X = journey.Body.X + Land.Between(journey.Body.X, other.X) };
            if (_others.TryGetValue(key, out var shown)) shown.Move(near);
            else _others[key] = new Shown(near);
        }
        foreach (var key in _others.Keys.Where(k => !seen.Contains(k)).ToArray()) _others.Remove(key);
    }

    /// <summary>A host can say anything, but not at any length.</summary>
    private static string Short(string words) => words.Length <= 2 * Wire.LongestSaying ? words : words[..(2 * Wire.LongestSaying)];

    private static void Demand(bool sound)
    {
        if (!sound) throw new InvalidDataException("It doesn't add up.");
    }
}

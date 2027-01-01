using System.Security.Cryptography;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net;

public sealed record HostRules
{
    /// <summary>What guests must know to come in, or null for anyone.</summary>
    public string? Password { get; init; }
    public int MostPlayers { get; init; } = 16;
}

/// <summary>
/// Runs a realm for whoever is linked to it. The same thing runs inside the game when you play alone, inside it when friends
/// join you, and by itself on a rented server.
///
/// Guests are told only about dimensions near them. Sending everything would be simpler, but then anyone who changed
/// their copy of the game could read off where every stronghold is, and where they live would be no secret at all.
/// </summary>
public sealed class Host : IDisposable
{
    /// <summary>Told about dimensions this near what they can see. The extra is for what comes into sight before word can reach them.</summary>
    private const int Near = Sight.Reach + 2;
    /// <summary>And told to forget them this far off. The gap stops one being sent over and over at the edge.</summary>
    private const int Far = 14;
    private const int Beat = 3, Tending = 15;
    /// <summary>Clicks the corruption may have spread, or been driven back, before everyone is told. That is a quarter of a square of land.</summary>
    private const double Creep = 0.001;
    private const int SilentTooLong = 20 * 60, SlowToEnter = 15 * 60;
    /// <summary>Ticks someone may catch up on after their connection stalls. Any more, and time was made up.</summary>
    private const double MostSaved = 30;
    private const int MostQueued = 90;
    /// <summary>Messages heard from one guest in one tick. The rest wait, so nobody can hold up the world by talking.</summary>
    private const int MostHeard = 40;

    private readonly HostRules _rules;
    private readonly List<Session> _sessions = [];
    private readonly System.Collections.Concurrent.ConcurrentQueue<ILink> _arriving = new();
    private volatile bool _closed;
    private long _tick;
    /// <summary>The round of the darkness it was when that was last looked at. One can end in the middle of somebody's turn.</summary>
    private int _round;

    private sealed class Session(ILink link, bool owner, long since)
    {
        public ILink Link { get; } = link;
        public bool IsOwner { get; } = owner;
        public byte[] Nonce { get; } = RandomNumberGenerator.GetBytes(32);
        public Traveller? Traveller { get; set; }
        public Queue<(uint Tick, Intent Want)> Wants { get; } = new();
        public uint Done { get; set; }
        /// <summary>Ticks they are owed. Grows as fast as time does, so nobody can act faster than time.</summary>
        public double Owed { get; set; }
        public HashSet<DimensionId> Known { get; } = [];
        public DimensionId Heading { get; set; }
        public long LastHeard { get; set; } = since;
        public long LastSpoke { get; set; } = long.MinValue / 2;
        public int PackSent { get; set; } = -1;
        public int QuestsSent { get; set; } = -1;
        public int CharacterSent { get; set; } = -1;
        public int DeckSent { get; set; } = -1;
        public BlightState BlightSent { get; set; } = new(double.NaN, 0);
        public Rounds RoundsSent { get; set; }
        public (Vendor? Who, int Changes, int Stays) StallSent { get; set; }
        /// <summary>What they have been told is on each sealed card they have had or seen.</summary>
        public Dictionary<int, SealedCard> Sealed { get; } = [];
        /// <summary>What they have been told is on each insurance card they have had or seen.</summary>
        public Dictionary<int, Policy> Policies { get; } = [];
        public (Chest? Chest, int Changes) ChestSent { get; set; }
        public int CompanySent { get; set; } = -1;
        /// <summary>How far each machine near them had got when they were last told, and which tick that was.</summary>
        public Dictionary<int, (int Changes, long When)> Followed { get; } = [];
        /// <summary>Whose claims they are told of wherever those are: their own, and their team's as they last heard who was in it.</summary>
        public HashSet<string> Ours { get; } = [];

        public void Send(Tell tell) => Link.Send(Wire.Write(tell));
    }

    public Host(Realm realm, HostRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(realm);
        (Realm, _rules, _round) = (realm, rules ?? new HostRules(), realm.Rounds.Now);
        realm.Told += (who, notice) => _sessions.Find(s => s.Traveller == who)?.Send(new Tell.Told(notice));
        realm.Lands.Changed += (id, x, row, tile) => Spread(id, s => s.Send(new Tell.Edit(id, x, row, tile)));
        realm.Lands.Fitted += (id, x, row, fitting) => Spread(id, s => s.Send(new Tell.Fit(id, x, row, fitting)));
        realm.Lands.Built += machine => Spread(machine.Dimension, s => Follow(s, [machine]));
        realm.Lands.Dismantled += machine => Spread(machine.Dimension, s =>
        {
            s.Followed.Remove(machine.Number);
            s.Send(new Tell.MachineGone(machine.Number));
        });
        realm.Lands.Overhauled += id =>
        {
            foreach (var s in _sessions) if (s.Known.Contains(id)) ShareAgain(s, id);
        };
        realm.Lands.Sites.Fell += hold =>
        {
            foreach (var s in _sessions) if (s.Traveller is not null) s.Send(new Tell.HoldsFell([hold.Key]));
        };
        realm.Claims.Changed += (claim, _) =>
        {
            var land = realm.Claims.StrongholdOf(claim.Holder);
            foreach (var s in _sessions)
                if (s.Known.Contains(claim.Dimension) || s.Ours.Contains(claim.Holder) || land?.Claims.Any(c => s.Ours.Contains(c.Holder)) == true) s.Send(land is not null ? new Tell.LandIs(land) : new Tell.ClaimGone(claim.Holder));
                else if (land is not null && IsNear(s, claim.Dimension)) Share(s, claim.Dimension);
        };
    }

    public Realm Realm { get; }

    /// <summary>Raised with a line for whoever runs the host to read.</summary>
    public event Action<string>? Logged;

    public int Players => Realm.Here.Count;

    /// <summary>Takes a new link. Safe to call from any thread.</summary>
    public void Accept(ILink link)
    {
        _arriving.Enqueue(link);
        // Disposing may have drained the queue before this link got into it.
        if (_closed) while (_arriving.TryDequeue(out var stale)) stale.Dispose();
    }

    /// <summary>A link for whoever is playing on the host itself.</summary>
    public ILink LinkOwner()
    {
        var (here, there) = MemoryLink.Pair();
        Welcome(here, owner: true);
        return there;
    }

    /// <summary>One tick: hear everyone, move everyone, tell everyone.</summary>
    public void Step()
    {
        _tick++;
        while (_arriving.TryDequeue(out var link)) Welcome(link, owner: false);
        foreach (var s in _sessions.ToArray()) Hear(s);
        foreach (var s in _sessions) if (s.Traveller is { } t) Play(s, t);
        Realm.Step();
        if (Realm.Rounds is var rounds && rounds.Now != _round)
        {
            _round = rounds.Now;
            Logged?.Invoke(rounds.Last == Outcome.Beaten ? $"{rounds.By} beat the heart of the darkness, and it is drawing back." : "The darkness took the town, and is drawing back.");
        }
        foreach (var s in _sessions) if (s.Traveller is { } t) Inform(s, t);
        for (var n = _sessions.Count - 1; n >= 0; n--) if (!_sessions[n].Link.IsOpen) PartFrom(_sessions[n]);
    }

    /// <summary>Says something to everyone, as the host.</summary>
    public void Announce(string words) => Tell("", words);

    public bool Kick(string name)
    {
        if (_sessions.Find(s => s.Traveller?.Name.Equals(name, StringComparison.OrdinalIgnoreCase) == true && !s.IsOwner) is not { } s) return false;
        TurnAway(s, "The host asked you to leave.");
        return true;
    }

    public void Dispose()
    {
        _closed = true;
        foreach (var s in _sessions.ToArray())
        {
            if (!s.IsOwner) TurnAway(s, "The host has closed.");
            PartFrom(s);
        }
        while (_arriving.TryDequeue(out var link)) link.Dispose();
    }

    private void Welcome(ILink link, bool owner)
    {
        var s = new Session(link, owner, _tick);
        _sessions.Add(s);
        s.Send(new Tell.Hello(Wire.Protocol, Land.Version, s.Nonce, _rules.Password is not null && !owner));
        // Room for a few to be on the doorstep, but not for a crowd that never comes in.
        if (!owner && _sessions.Count > _rules.MostPlayers + 16) TurnAway(s, "The host is full.");
    }

    private void Hear(Session s)
    {
        try
        {
            for (var heard = 0; heard < MostHeard && s.Link.IsOpen && s.Link.TryReceive(out var message); heard++)
            {
                s.LastHeard = _tick;
                var ask = Wire.ReadAsk(message);
                if (s.Traveller is { } t) Answer(s, t, ask);
                else if (ask is Ask.Enter enter) Admit(s, enter);
                else throw new InvalidDataException("Nobody spoke to them yet.");
            }
        }
        catch (InvalidDataException e) { TurnAway(s, $"Your game sent something this host can't read. {e.Message}"); }
        if (s.IsOwner || !s.Link.IsOpen) return;
        if (_tick - s.LastHeard > (s.Traveller is null ? SlowToEnter : SilentTooLong)) TurnAway(s, "Nothing was heard from you for too long.");
    }

    private void Admit(Session s, Ask.Enter enter)
    {
        if (enter.Protocol != Wire.Protocol)
        {
            TurnAway(s, enter.Protocol < Wire.Protocol ? "Your game is older than this host. Update it to join." : "This host is older than your game. Its owner needs to update it.");
            return;
        }
        if (Identity.Verify(enter.PublicKey, enter.Signature, s.Nonce, s.Link.Binding.Span, enter.Name) is not { } key)
        {
            TurnAway(s, "You couldn't prove who you are.");
            return;
        }
        if (_rules.Password is { } password && !s.IsOwner && !CryptographicOperations.FixedTimeEquals(enter.Password, Identity.ProvePassword(password, s.Nonce, s.Link.Binding.Span)))
        {
            TurnAway(s, "That isn't the password.");
            return;
        }
        if (!s.IsOwner && Realm.Here.Count >= _rules.MostPlayers)
        {
            TurnAway(s, "The host is full.");
            return;
        }
        switch (Realm.Join(key, enter.Name, out var traveller))
        {
            case Entry.BadName: TurnAway(s, "You need a name, with letters or numbers in it."); return;
            case Entry.NameTaken: TurnAway(s, $"Someone else is called {enter.Name} here. Choose another name."); return;
            case Entry.AlreadyHere: TurnAway(s, "You are already here, from another window or computer."); return;
        }
        s.Traveller = traveller;
        s.Send(new Tell.Welcome(Realm.Seed, Realm.World, Realm.Mode, traveller!.Name, s.IsOwner ? 1 : Beat));
        s.Send(new Tell.BeltIs(traveller.Belt));
        if (Realm.Lands.Sites.Fallen.Count > 0) s.Send(new Tell.HoldsFell(Realm.Lands.Sites.Fallen));
        Introduce(s, traveller);
        Tend(s, traveller);
        if (!s.IsOwner) Tell("", $"{traveller.Name} is here.", but: s);
    }

    private void Answer(Session s, Traveller t, Ask ask)
    {
        switch (ask)
        {
            case Ask.Act act:
                for (var n = 0; n < act.Wants.Count; n++)
                {
                    var tick = act.First + (uint)n;
                    if (tick > s.Done && (s.Wants.Count == 0 || tick > s.Wants.Last().Tick)) s.Wants.Enqueue((tick, act.Wants[n]));
                }
                // Too far behind to catch up honestly. They lose the oldest of it and are put right.
                while (s.Wants.Count > MostQueued) s.Done = s.Wants.Dequeue().Tick;
                break;
            case Ask.Talk talk: Realm.Talk(t, talk.To); break;
            case Ask.Take take: Realm.Take(t, take.From, take.Which); break;
            case Ask.GiveUp give: Realm.GiveUp(t, give.Which); break;
            case Ask.Make make: Realm.Make(t, make.Which); break;
            case Ask.Upgrade upgrade: Realm.Upgrade(t, upgrade.Station); break;
            case Ask.ShowOut: Realm.ShowOut(t); break;
            case Ask.Open open: Realm.Open(t, open.At); break;
            case Ask.Shut: Realm.Open(t, null); break;
            case Ask.PutIn put: Realm.PutIn(t, put.Item, put.Count); break;
            case Ask.TakeOut take: Realm.TakeOut(t, take.Item, take.Count); break;
            case Ask.Choose choose: Realm.Choose(t, choose.Class); break;
            case Ask.Raise raise: Realm.Raise(t, raise.Kind); break;
            case Ask.Drop drop: Realm.Drop(t, drop.Item, drop.Count); break;
            case Ask.PickUp: Realm.PickUp(t); break;
            case Ask.Dress dress: Realm.Dress(t, dress.Looks); break;
            case Ask.TeamUp team: Realm.TeamUp(t, team.With); break;
            case Ask.PartWith part: Realm.PartWith(t, part.Who); break;
            case Ask.Work work: Realm.Work(t, work.At); break;
            case Ask.Arrange arrange: Realm.Arrange(t, arrange.Belt); break;
            case Ask.Snap: Realm.Snap(t); break;
            case Ask.Discard discard: Realm.Discard(t, discard.Which); break;
            case Ask.Hail hail: Realm.Hail(t, hail.Visit); break;
            case Ask.Barter barter: Realm.Barter(t, barter.Which); break;
            case Ask.Seal seal: Realm.Seal(t, seal.Which); break;
            case Ask.Unseal unseal: Realm.Unseal(t, unseal.Item); break;
            case Ask.Mend mend: Realm.Mend(t, mend.At); break;
            case Ask.Insure: Realm.Insure(t); break;
            case Ask.Say say when _tick - s.LastSpoke > 20:
                var words = new string([.. say.Words.Where(c => !char.IsControl(c)).Take(Wire.LongestSaying)]).Trim();
                if (words.Length == 0) break;
                s.LastSpoke = _tick;
                Tell(t.Name, words);
                break;
        }
    }

    private void Play(Session s, Traveller t)
    {
        // A shade over one, because no two clocks quite agree and a queue must be able to empty.
        s.Owed = Math.Min(MostSaved, s.Owed + 1.02);
        while (s.Owed >= 1 && s.Wants.TryDequeue(out var next))
        {
            s.Owed--;
            Realm.Act(t, next.Want);
            s.Done = next.Tick;
            // They come two at a time. Taken one to a tick while they keep up, a guest and whatever carries them stay in step.
            if (s.Wants.Count <= 1) break;
        }
    }

    private void Inform(Session s, Traveller t)
    {
        if (s.CompanySent != Realm.CompanyChanges) Introduce(s, t);
        if (_tick % Tending == 0 || t.Journey.Curtain.Heading != s.Heading) Tend(s, t);
        if (s.CharacterSent != t.Journey.Character.Changes)
        {
            s.CharacterSent = t.Journey.Character.Changes;
            s.Send(new Tell.CharacterIs(t.Journey.Character.State));
        }
        if (s.PackSent != t.Journey.Pack.Changes)
        {
            s.PackSent = t.Journey.Pack.Changes;
            Reveal(s, t.Journey.Pack.Counts.Keys);
            s.Send(new Tell.PackIs(t.Journey.Pack.List));
        }
        var chest = (t.Journey.Opened, t.Journey.Opened?.Changes ?? 0);
        if (s.ChestSent != chest)
        {
            s.ChestSent = chest;
            if (t.Journey.Opened is { } opened) Reveal(s, opened.Holds.Keys);
            s.Send(new Tell.ChestIs(t.Journey.Opened));
        }
        if (s.QuestsSent != t.Quests.Changes)
        {
            s.QuestsSent = t.Quests.Changes;
            s.Send(new Tell.QuestsAre(t.Quests.Finished, t.Quests.Taken));
        }
        if (s.DeckSent != t.Journey.Deck.Changes)
        {
            s.DeckSent = t.Journey.Deck.Changes;
            s.Send(new Tell.DeckIs(t.Journey.Deck.Taken));
        }
        var stall = t.Hailed is { } vendor ? (vendor, vendor.Changes, vendor.Stall.Stays) : default((Vendor?, int, int));
        if (s.StallSent != stall)
        {
            s.StallSent = stall;
            s.Send(new Tell.StallIs(t.Hailed?.Stall));
        }
        if (s.RoundsSent != Realm.Rounds)
        {
            s.RoundsSent = Realm.Rounds;
            s.Send(new Tell.RoundsAre(Realm.Rounds));
        }
        if (!s.IsOwner && _tick % Beat != 0) return;
        if (Realm.Lands.Blight.State is var blight && !(Math.Abs(blight.Reach - s.BlightSent.Reach) < Creep && (blight.IsEbbing, blight.IsWaste) == (s.BlightSent.IsEbbing, s.BlightSent.IsWaste)))
        {
            s.BlightSent = blight;
            s.Send(new Tell.BlightIs(blight));
        }
        s.Send(new Tell.Moment(s.Done, t.Journey.Body.State, t.Journey.Curtain.State, (float)t.Journey.Health, (float)t.Journey.Fallen, Realm.HeartNear(t), Moved(s, t), [.. Realm.Around(t).Take(Wire.MostAtOnce)],
            [.. Realm.FlightsAround(t).Take(Wire.MostAtOnce)], [.. Realm.SnaresAround(t).Take(Wire.MostAtOnce)]));
    }

    /// <summary>
    /// Tells someone what is on each of these that is a sealed card. Only what they carry, or have in front of them: there
    /// is a place on every one, and it may well be somebody's stronghold.
    /// </summary>
    private void Reveal(Session s, IEnumerable<Item> items)
    {
        foreach (var item in items)
        {
            if (item.AsSealed is { } number && Realm.Sealed[item] is { } on && s.Sealed.GetValueOrDefault(number) != on)
            {
                s.Sealed[number] = on;
                s.Send(new Tell.SealedIs(number, on));
            }
            if (item.AsPolicy is { } policyNumber && Realm.Policies[item] is { } policy && !ReferenceEquals(s.Policies.GetValueOrDefault(policyNumber), policy))
            {
                s.Policies[policyNumber] = policy;
                s.Send(new Tell.PolicyIs(policyNumber, policy));
            }
        }
    }

    private static readonly (int Number, Motion Motion)[] Still = [];

    /// <summary>
    /// Whatever near someone has moved since they were last told where it was. If that is more than one message may hold,
    /// what has waited longest goes first and the rest goes next time, so nothing is ever left out for good.
    /// </summary>
    private IReadOnlyList<(int Number, Motion Motion)> Moved(Session s, Traveller t)
    {
        if (s.Followed.Count == 0) return Still;
        List<Machine> moved = [];
        foreach (var machine in Realm.MachinesAround(t))
            if (s.Followed.TryGetValue(machine.Number, out var told) && told.Changes != machine.Changes) moved.Add(machine);
        if (moved.Count > Wire.MostAtOnce) moved = [.. moved.OrderBy(m => s.Followed[m.Number].When).Take(Wire.MostAtOnce)];
        var motions = new (int Number, Motion Motion)[moved.Count];
        for (var n = 0; n < moved.Count; n++)
        {
            s.Followed[moved[n].Number] = (moved[n].Changes, _tick);
            motions[n] = (moved[n].Number, moved[n].Motion);
        }
        return motions;
    }

    /// <summary>
    /// Tells a guest who else there is. They are told where their own team's strongholds are, however far off, and to
    /// forget those of anyone who is no longer in it.
    /// </summary>
    private void Introduce(Session s, Traveller t)
    {
        s.CompanySent = Realm.CompanyChanges;
        var company = Realm.Company(t);
        s.Send(new Tell.CompanyIs(company));
        var ours = company.Where(p => p.Bond is Bond.You or Bond.Teammate).Select(p => p.Name).ToHashSet();
        bool IsSecret(string holder) => Realm.Claims.Of(holder) is { } claim && !s.Known.Contains(claim.Dimension);
        foreach (var holder in s.Ours.Except(ours)) if (IsSecret(holder)) s.Send(new Tell.ClaimGone(holder));
        foreach (var land in ours.Except(s.Ours).Where(IsSecret).Select(Realm.Claims.StrongholdOf).Distinct()) s.Send(new Tell.LandIs(land!));
        s.Ours.Clear();
        s.Ours.UnionWith(ours);
    }

    /// <summary>Tells a guest about dimensions they have come near, and to forget those they have left.</summary>
    private void Tend(Session s, Traveller t)
    {
        s.Heading = t.Journey.Curtain.Heading;
        var view = t.Journey.Curtain.InView.ToArray();
        List<DimensionId>? gone = null;
        foreach (var id in s.Known) if (!Sees(view, id, Far)) (gone ??= []).Add(id);
        if (gone is not null)
            foreach (var id in gone)
            {
                s.Known.Remove(id);
                foreach (var machine in Realm.Lands.Machines.In(id)) s.Followed.Remove(machine.Number);
                s.Send(new Tell.Forget(id));
            }
        foreach (var id in Realm.Edits.Touched.Concat(Realm.Claims.All.Select(c => c.Dimension)).ToArray())
            if (!s.Known.Contains(id) && Sees(view, id, Near)) Share(s, id);
    }

    private static bool Sees(DimensionId[] view, DimensionId id, int within)
    {
        foreach (var v in view) if (v.ClicksTo(id) <= within) return true;
        return false;
    }

    private bool IsNear(Session s, DimensionId id)
    {
        if (s.Traveller is not { } t) return false;
        foreach (var v in t.Journey.Curtain.InView) if (v.ClicksTo(id) <= Near) return true;
        return false;
    }

    private void Share(Session s, DimensionId id)
    {
        if (!s.Known.Add(id)) return;
        s.Send(new Tell.Page(id, Realm.Edits.Pack(id)));
        foreach (var land in Realm.Claims.Strongholds) if (land.Dimension == id) s.Send(new Tell.LandIs(land));
        Follow(s, Realm.Lands.Machines.In(id));
    }

    /// <summary>Tells a guest all about a dimension from the beginning, because too much of it is not what it was.</summary>
    private void ShareAgain(Session s, DimensionId id)
    {
        s.Known.Remove(id);
        foreach (var number in s.Followed.Keys.Where(n => Realm.Lands.Machines[n] is not { } machine || machine.Dimension == id).ToArray()) s.Followed.Remove(number);
        s.Send(new Tell.Forget(id));
        Share(s, id);
    }

    /// <summary>Tells a guest of machines, as many to a message as it may hold: one apiece, and a place full of them would be more messages than a link lets wait.</summary>
    private void Follow(Session s, IEnumerable<Machine> machines)
    {
        foreach (var some in machines.Chunk(Wire.MostAtOnce))
        {
            foreach (var machine in some) s.Followed[machine.Number] = (machine.Changes, _tick);
            s.Send(new Tell.MachinesAre(some));
        }
    }

    /// <summary>Tells everyone who knows a dimension about a change to it, and all about it to anyone who has only now come to need to.</summary>
    private void Spread(DimensionId id, Action<Session> tell)
    {
        foreach (var s in _sessions)
            if (s.Known.Contains(id)) tell(s);
            else if (IsNear(s, id)) Share(s, id);
    }

    /// <param name="but">Somebody who knows already.</param>
    private void Tell(string who, string words, Session? but = null)
    {
        foreach (var s in _sessions) if (s.Traveller is not null && s != but) s.Send(new Tell.Said(who, words));
        Logged?.Invoke(who.Length == 0 ? words : $"<{who}> {words}");
    }

    private void TurnAway(Session s, string why)
    {
        s.Send(new Tell.Refused(why));
        s.Link.Close(why);
        Logged?.Invoke($"Turned away {s.Traveller?.Name ?? "someone at the door"}: {why}");
    }

    private void PartFrom(Session s)
    {
        if (!_sessions.Remove(s)) return;
        if (s.Traveller is { } t)
        {
            Realm.Leave(t);
            if (!s.IsOwner) Tell("", $"{t.Name} has gone.");
        }
        s.Link.Dispose();
    }
}

using System.Diagnostics.CodeAnalysis;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;

namespace Shadows.Net.Tests;

/// <summary>A link that takes its time: messages sent on one tick arrive some ticks later, as over the internet.</summary>
internal sealed class SlowLink(ILink link, Func<int> ticks) : ILink
{
    private readonly Queue<(long Due, byte[] Message)> _out = new(), _in = new();
    private long _now;

    public long Received { get; private set; }
    public int Messages { get; private set; }

    public void Tick()
    {
        _now++;
        while (_out.TryPeek(out var next) && next.Due <= _now) link.Send(_out.Dequeue().Message);
        while (link.TryReceive(out var message)) _in.Enqueue((Math.Max(_now + ticks(), _in.Count > 0 ? _in.Last().Due : 0), message));
    }

    public ReadOnlyMemory<byte> Binding => link.Binding;
    public bool IsOpen => link.IsOpen;
    public string? Ending => link.Ending;
    public void Send(byte[] message) => _out.Enqueue((Math.Max(_now + ticks(), _out.Count > 0 ? _out.Last().Due : 0), message));

    public bool TryReceive([NotNullWhen(true)] out byte[]? message)
    {
        message = _in.TryPeek(out var next) && next.Due <= _now ? _in.Dequeue().Message : null;
        Received += message?.Length ?? 0;
        Messages += message is null ? 0 : 1;
        return message is not null;
    }

    public void Close(string why) => link.Close(why);
    public void Dispose() => link.Dispose();
}

/// <summary>A host and some guests around one table, all moved by the same clock.</summary>
internal sealed class Table : IDisposable
{
    public static readonly DimensionId Middle = DimensionId.Parse("7772-7987-7777");

    private readonly List<(Guest Guest, SlowLink? Link)> _guests = [];
    private readonly List<Identity> _keys = [];

    public Table(Realm? realm = null, HostRules? rules = null) => Host = new Host(realm ?? new Realm(random: new Random(5)) { Arrivals = (Middle, 0) }, rules);

    public Host Host { get; }
    public Realm Realm => Host.Realm;

    public Traveller this[string name] => Realm.Here.Single(t => t.Name == name);

    public Guest Seat(string name, Func<int>? delay = null, string? password = null, Identity? key = null)
    {
        if (key is null) _keys.Add(key = Identity.New());
        var (here, there) = MemoryLink.Pair();
        Host.Accept(here);
        var slow = delay is null ? null : new SlowLink(there, delay);
        var guest = new Guest(slow is null ? there : slow, key, name, password);
        _guests.Add((guest, slow));
        return guest;
    }

    public Guest SeatOwner(string name)
    {
        _keys.Add(Identity.New());
        var guest = new Guest(Host.LinkOwner(), _keys[^1], name);
        _guests.Add((guest, null));
        return guest;
    }

    public int MessagesTo(Guest guest) => _guests.Single(g => g.Guest == guest).Link!.Messages;

    public long ReceivedBy(Guest guest) => _guests.Single(g => g.Guest == guest).Link!.Received;

    public void Run(int ticks, Func<Guest, int, Intent>? want = null)
    {
        for (var n = 0; n < ticks; n++)
        {
            foreach (var (guest, link) in _guests)
            {
                link?.Tick();
                guest.Hear();
                guest.Act(want?.Invoke(guest, n) ?? new Intent());
            }
            Host.Step();
        }
    }

    public void Dispose()
    {
        Host.Dispose();
        foreach (var (guest, _) in _guests) guest.Dispose();
        foreach (var key in _keys) key.Dispose();
    }
}

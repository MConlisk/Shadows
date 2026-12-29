using System.Net.Sockets;
using System.Security.Authentication;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Net;

namespace Shadows.Game;

/// <summary>
/// One sitting at the game: a guest in some world, and that world's host too if it is on this computer. Playing alone and
/// playing with others are the same thing from here on.
/// </summary>
internal sealed class Sitting : IDisposable
{
    private readonly CancellationTokenSource _given = new(TimeSpan.FromSeconds(12));
    private readonly Profile _me;
    private readonly string? _password;
    private readonly string _where;
    private Task<TlsLink>? _calling;
    private Keeper? _keeper;
    private Recollection? _seen;

    private Sitting(Profile me, string where, string? password) => (_me, _where, _password) = (me, where, password);

    /// <summary>Null while the call is being answered.</summary>
    public Guest? Guest { get; private set; }
    /// <summary>Why there is nothing to go on with, once there isn't.</summary>
    public string? Ending { get; private set; }
    public int? Port => _keeper?.Port;
    /// <summary>The world is on this computer.</summary>
    public bool IsMine => _keeper is not null;
    /// <summary>What you have seen of this world, now and before. Nothing yet, while you are still on your way in.</summary>
    public Recollection Seen => _seen ??= Guest is { Lands: not null } guest && IsKept ? _me.Recall(guest.World, _keeper is not null) : new Recollection();
    /// <summary>Where the pictures on your cards of this world are kept, or null if they aren't.</summary>
    public string? CardsPath => Guest is { Lands: not null } guest && IsKept ? _me.CardsPath(guest.World, _keeper is not null) : null;
    /// <summary>Whether whatever you do here will still be so next time.</summary>
    public bool IsKept { get; private init; } = true;
    public string Doing => Guest is null ? $"Calling {_where}..." : "Waking the land...";

    /// <summary>Opens a world on this computer, and with a port, lets others into it.</summary>
    public static Sitting Here(RealmFile file, Profile me, int? port = null, string? password = null)
    {
        var sitting = new Sitting(me, "home", null) { IsKept = file.IsKept };
        sitting._keeper = new Keeper(file, new HostRules { Password = string.IsNullOrEmpty(password) ? null : password }, port, me.HostKeyPath);
        sitting.Guest = new Guest(sitting._keeper.LinkOwner(), me.Me, me.Name);
        sitting._keeper.Start();
        return sitting;
    }

    public static Sitting There(string host, int port, Profile me, string? password)
    {
        var sitting = new Sitting(me, host, password);
        sitting._calling = TlsLink.Dial(host, port, me.Known, sitting._given.Token);
        return sitting;
    }

    public string? TakeTrouble() => _keeper?.TakeTrouble();

    /// <summary>Hears what has happened. Call once a tick, before acting.</summary>
    public void Hear()
    {
        if (_calling is { IsCompleted: true } call)
        {
            _calling = null;
            if (call.IsCompletedSuccessfully) Guest = new Guest(call.Result, _me.Me, _me.Name, _password);
            else Ending = Why(call.Exception?.GetBaseException());
        }
        Guest?.Hear();
        if (Guest?.State == GuestState.Gone) Ending ??= Guest.Parting;
    }

    /// <summary>Leaves, and if the world is here, saves it. Returns what went wrong with that, if anything did.</summary>
    public string? Leave()
    {
        _given.Cancel();
        // Answered just as we hung up.
        _ = _calling?.ContinueWith(call => call.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        Guest?.Dispose();
        _keeper?.Dispose();
        // Only once, and only when the world itself is safe.
        if (_seen is { } seen && IsKept && Guest is { } guest) _me.Keep(seen, guest.World, _keeper is not null);
        _seen = null;
        return _keeper?.TakeTrouble();
    }

    public void Dispose()
    {
        Leave();
        _given.Dispose();
    }

    private string Why(Exception? e) => e switch
    {
        OperationCanceledException => $"{_where} didn't answer. Check the address, and that the host is running and lets people in from outside.",
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain } => $"There is no computer called {_where}.",
        SocketException { SocketErrorCode: SocketError.ConnectionRefused } => $"Nothing is running there: {_where} is there but isn't hosting on that port.",
        SocketException => $"Couldn't reach {_where}: {e.Message}.",
        AuthenticationException or IOException => $"Something answered at {_where}, but it isn't a Shadows host.",
        InvalidDataException => e.Message,
        _ => $"Couldn't join {_where}.",
    };
}

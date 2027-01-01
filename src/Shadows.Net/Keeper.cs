using System.Collections.Concurrent;
using System.Diagnostics;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net;

/// <summary>
/// Keeps a host going: sixty ticks a second on a thread of its own, saved every so often. A thread of its own because the
/// game's window can stall, while it is dragged about for instance, and guests shouldn't stall with it.
/// </summary>
public sealed class Keeper : IDisposable
{
    private const int TicksPerSecond = 60, BetweenSaves = 30 * TicksPerSecond;
    /// <summary>After a pause longer than this, as when a laptop sleeps, time is let go and not made up.</summary>
    private const int MostToMakeUp = 30;

    private readonly RealmFile _file;
    private readonly Host _host;
    private readonly Door? _door;
    private readonly Thread _thread;
    private readonly ConcurrentQueue<Action<Host>> _asked = new();
    private volatile bool _stopping;
    private volatile string? _trouble;

    /// <param name="port">Where to let others in, or null to keep the world to yourself.</param>
    /// <param name="keyPath">Where the host's own key is kept, if it has a port.</param>
    /// <exception cref="System.Net.Sockets.SocketException">The port is taken, or not allowed.</exception>
    public Keeper(RealmFile file, HostRules? rules = null, int? port = null, string? keyPath = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        _file = file;
        (var realm, _trouble) = file.Open();
        _host = new Host(realm, rules);
        _host.Logged += line => Logged?.Invoke(line);
        try { if (port is { } p) _door = new Door(_host, p, keyPath ?? throw new ArgumentNullException(nameof(keyPath))); }
        catch
        {
            file.Dispose(); // Or the world would stay shut to whoever tries again on another port.
            throw;
        }
        _thread = new Thread(Run) { Name = "Host", IsBackground = true };
    }

    /// <summary>Raised on the host's thread with a line for whoever runs it.</summary>
    public event Action<string>? Logged;

    public int? Port => _door?.Port;
    public Mode Mode => _host.Realm.Mode;

    /// <summary>Whatever last went wrong with the save, once.</summary>
    public string? TakeTrouble() => Interlocked.Exchange(ref _trouble, null);

    /// <summary>Starts the world. The owner's link has to be asked for first, if they are playing too.</summary>
    public void Start() => _thread.Start();

    public ILink LinkOwner() => _host.LinkOwner();

    /// <summary>Does something between one tick and the next. Safe from any thread.</summary>
    public void Do(Action<Host> what) => _asked.Enqueue(what);

    public void Save() => Do(_ =>
    {
        if (Keep()) Logged?.Invoke("Saved.");
    });

    /// <summary>Stops the world, saves it and tells everyone.</summary>
    public void Dispose()
    {
        if (_stopping) return;
        _stopping = true;
        // Shut the door first, so nobody new is let in while the world is closing and saving.
        _door?.Dispose();
        if (_thread.ThreadState.HasFlag(System.Threading.ThreadState.Unstarted)) _host.Dispose();
        else _thread.Join();
        _file.Dispose();
    }

    private void Run()
    {
        var clock = Stopwatch.StartNew();
        var (done, untilSave) = (0L, BetweenSaves);
        while (!_stopping)
        {
            while (_asked.TryDequeue(out var what)) what(_host);
            var due = (long)(clock.Elapsed.TotalSeconds * TicksPerSecond);
            done = Math.Max(done, due - MostToMakeUp);
            if (done >= due)
            {
                Thread.Sleep(1);
                continue;
            }
            _host.Step();
            done++;
            if (--untilSave > 0) continue;
            untilSave = BetweenSaves;
            Keep();
        }
        Keep();
        var guests = _door is not null && _host.Players > 0;
        _host.Dispose();
        if (guests) Thread.Sleep(300); // Long enough for goodbyes to be sent.
    }

    private bool Keep()
    {
        try
        {
            _file.Save(_host.Realm);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _trouble = $"Couldn't save: {e.Message}";
            Logged?.Invoke(_trouble);
            return false;
        }
    }
}

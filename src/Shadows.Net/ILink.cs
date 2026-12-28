using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Shadows.Net;

/// <summary>Two ends that pass whole messages, in order, and never wait. What lies between is nobody else's business.</summary>
public interface ILink : IDisposable
{
    /// <summary>
    /// Bytes that only the two ends of this very link share. Signing them proves the signer is on this link and not
    /// on another one that somebody is passing along.
    /// </summary>
    ReadOnlyMemory<byte> Binding { get; }
    bool IsOpen { get; }
    /// <summary>Why it closed, if it has.</summary>
    string? Ending { get; }
    void Send(byte[] message);
    bool TryReceive([NotNullWhen(true)] out byte[]? message);
    /// <summary>Sends what is waiting, then closes.</summary>
    void Close(string why);
}

/// <summary>A link between two parts of one program: how you play in a world on your own computer.</summary>
public sealed class MemoryLink : ILink
{
    private readonly ConcurrentQueue<byte[]> _in, _out;
    private MemoryLink? _other;

    private MemoryLink(ConcurrentQueue<byte[]> from, ConcurrentQueue<byte[]> to) => (_in, _out) = (from, to);

    public static (MemoryLink Host, MemoryLink Guest) Pair()
    {
        var (up, down) = (new ConcurrentQueue<byte[]>(), new ConcurrentQueue<byte[]>());
        var (host, guest) = (new MemoryLink(up, down), new MemoryLink(down, up));
        (host._other, guest._other) = (guest, host);
        return (host, guest);
    }

    public ReadOnlyMemory<byte> Binding => default;
    public bool IsOpen => Ending is null;
    public string? Ending { get; private set; }

    public void Send(byte[] message)
    {
        if (IsOpen) _out.Enqueue(message);
    }

    public bool TryReceive([NotNullWhen(true)] out byte[]? message) => _in.TryDequeue(out message);

    public void Close(string why)
    {
        Ending ??= why;
        if (_other is { } other) other.Ending ??= why;
    }

    public void Dispose() => Close("Closed.");
}

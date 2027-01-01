using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;

namespace Shadows.Net;

/// <summary>
/// A link over the internet: encrypted, over TCP. Land is remade at each end and only changes are sent, so there is little to
/// carry, and everything in it matters and must arrive in order.
/// </summary>
public sealed class TlsLink : ILink
{
    /// <summary>The largest message each side will accept. A player has nothing long to say; a dimension full of buildings is large.</summary>
    public const int MostFromGuest = 16 * 1024, MostFromHost = 64 * 1024 * 1024;
    /// <summary>Messages that may pile up before the other end is given up on, and how many times the longest one in all.</summary>
    private const int MostWaiting = 6000, MostWaitingLongs = 32;

    private readonly TcpClient _socket;
    private readonly SslStream _stream;
    private readonly int _longest;
    private readonly ConcurrentQueue<byte[]> _in = new();
    private readonly Channel<byte[]> _out = Channel.CreateUnbounded<byte[]>();
    private readonly CancellationTokenSource _over = new();
    private string? _ending;
    private long _waiting;

    private TlsLink(TcpClient socket, SslStream stream, byte[] binding, int longest)
    {
        (_socket, _stream, Binding, _longest) = (socket, stream, binding, longest);
        _ = Task.Run(ReadAll);
        _ = Task.Run(WriteAll);
    }

    public ReadOnlyMemory<byte> Binding { get; }
    public bool IsOpen => Volatile.Read(ref _ending) is null;
    public string? Ending => Volatile.Read(ref _ending);
    public string From => _socket.Client.RemoteEndPoint?.ToString() ?? "somewhere";

    /// <summary>
    /// Calls a host. Hosts sign their own certificates, since players run them and there is no authority to ask. So this works as
    /// SSH does: the first time, the host's certificate is remembered, and after that it has to be the same one.
    /// </summary>
    public static async Task<TlsLink> Dial(string host, int port, KnownHosts known, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(known);
        var socket = new TcpClient();
        SslStream? stream = null;
        try
        {
            await socket.ConnectAsync(host, port, cancel).ConfigureAwait(false);
            socket.NoDelay = true;
            byte[] seen = [];
            var trusted = false;
            stream = new SslStream(socket.GetStream(), false, (_, certificate, _, _) =>
            {
                if (certificate is null) return false;
                seen = SHA256.HashData(certificate.GetRawCertData());
                return trusted = known.IsWho(host, port, seen);
            });
            try { await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "shadows" }, cancel).ConfigureAwait(false); }
            catch (AuthenticationException) when (seen.Length > 0 && !trusted)
            {
                throw new InvalidDataException($"{host} isn't the server it was last time. If its owner has moved it or set it up again, take its line out of {known.Path} and try once more.");
            }
            known.Remember(host, port, seen);
            return new TlsLink(socket, stream, seen, MostFromHost);
        }
        catch
        {
            stream?.Dispose();
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Answers a call.</summary>
    public static async Task<TlsLink> Answer(TcpClient socket, X509Certificate2 certificate, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentNullException.ThrowIfNull(certificate);
        socket.NoDelay = true;
        var stream = new SslStream(socket.GetStream(), false);
        try
        {
            await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, cancel).ConfigureAwait(false);
            return new TlsLink(socket, stream, SHA256.HashData(certificate.RawData), MostFromGuest);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public void Send(byte[] message)
    {
        if (!IsOpen) return;
        if (_out.Reader.Count > MostWaiting) Drop("The connection couldn't keep up.");
        else _out.Writer.TryWrite(message);
    }

    public bool TryReceive([NotNullWhen(true)] out byte[]? message)
    {
        if (!_in.TryDequeue(out message)) return false;
        Interlocked.Add(ref _waiting, -message.Length);
        return true;
    }

    public void Close(string why)
    {
        if (Interlocked.CompareExchange(ref _ending, why, null) is not null) return;
        _out.Writer.TryComplete();
        _over.CancelAfter(TimeSpan.FromSeconds(3));
    }

    public void Dispose() => Close("Closed.");

    private void Drop(string why)
    {
        Interlocked.CompareExchange(ref _ending, why, null);
        _out.Writer.TryComplete();
        _over.Cancel();
        _socket.Dispose();
    }

    private async Task ReadAll()
    {
        var head = new byte[4];
        try
        {
            while (true)
            {
                await _stream.ReadExactlyAsync(head, _over.Token).ConfigureAwait(false);
                var length = BinaryPrimitives.ReadInt32LittleEndian(head);
                if (length < 1 || length > _longest)
                {
                    Drop("The other end sent something that makes no sense.");
                    return;
                }
                var message = new byte[length];
                await _stream.ReadExactlyAsync(message, _over.Token).ConfigureAwait(false);
                if (Interlocked.Add(ref _waiting, length) > (long)_longest * MostWaitingLongs || _in.Count > MostWaiting)
                {
                    Drop("The other end sent too much at once.");
                    return;
                }
                _in.Enqueue(message);
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException or InvalidOperationException) { Drop("The connection was lost."); }
    }

    private async Task WriteAll()
    {
        var head = new byte[4];
        try
        {
            await foreach (var message in _out.Reader.ReadAllAsync(_over.Token).ConfigureAwait(false))
            {
                BinaryPrimitives.WriteInt32LittleEndian(head, message.Length);
                await _stream.WriteAsync(head, _over.Token).ConfigureAwait(false);
                await _stream.WriteAsync(message, _over.Token).ConfigureAwait(false);
                if (_out.Reader.Count == 0) await _stream.FlushAsync(_over.Token).ConfigureAwait(false);
            }
            await _stream.ShutdownAsync().WaitAsync(_over.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException or InvalidOperationException) { }
        Drop("The connection was lost.");
    }
}

/// <summary>The certificate each host showed the first time, one to a line, in a file people can read and edit.</summary>
public sealed class KnownHosts(string path)
{
    private readonly Lock _lock = new();

    public string Path { get; } = path;

    /// <summary>Whether this may be who we think. Someone never met before may be.</summary>
    internal bool IsWho(string host, int port, byte[] print)
    {
        lock (_lock) return Find(host, port) is not { } before || before == Convert.ToHexString(print);
    }

    internal void Remember(string host, int port, byte[] print)
    {
        lock (_lock)
        {
            if (Find(host, port) is not null) return;
            if (System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path)) is { } folder) Directory.CreateDirectory(folder);
            File.AppendAllText(Path, $"{Name(host, port)} {Convert.ToHexString(print)}{Environment.NewLine}");
        }
    }

    private string? Find(string host, int port) =>
        !File.Exists(Path) ? null : File.ReadLines(Path).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).FirstOrDefault(l => l.Length == 2 && l[0] == Name(host, port))?[1];

    private static string Name(string host, int port) => $"{host.ToLowerInvariant()}:{port}";
}

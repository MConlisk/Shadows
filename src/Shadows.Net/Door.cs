using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Shadows.Net;

/// <summary>Where guests from other computers come in. Answers calls on its own time and hands each link to the host.</summary>
public sealed class Door : IDisposable
{
    public const int UsualPort = 7432;
    /// <summary>Calls being answered at once. Anyone past that has to try again.</summary>
    private const int MostAnswering = 32;

    private readonly TcpListener _listener;
    private readonly X509Certificate2 _certificate;
    private readonly CancellationTokenSource _shut = new();
    private readonly SemaphoreSlim _answering = new(MostAnswering);

    /// <param name="keyPath">Where the host's own key is kept, so guests can tell it is the same host next time.</param>
    /// <exception cref="SocketException">The port is taken, or not allowed.</exception>
    public Door(Host host, int port, string keyPath)
    {
        ArgumentNullException.ThrowIfNull(host);
        _certificate = Certificate(keyPath);
        _listener = TcpListener.Create(port);
        try { _listener.Start(); }
        catch
        {
            _certificate.Dispose();
            throw;
        }
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(() => Open(host));
    }

    public int Port { get; }

    /// <summary>Addresses on the local network this computer might be reached at.</summary>
    public static IEnumerable<string> LocalAddresses() =>
        System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !a.ToString().StartsWith("169.254.", StringComparison.Ordinal)).Select(a => a.ToString()).Distinct();

    public void Dispose()
    {
        _shut.Cancel();
        _listener.Stop();
    }

    /// <summary>Splits "place", "place:port" or "[address]:port". False if it can't be either.</summary>
    public static bool TryParse(string? text, out string host, out int port)
    {
        (host, port) = ((text ?? "").Trim(), UsualPort);
        var colon = host.LastIndexOf(':');
        // More than one colon and no brackets is a bare IPv6 address.
        if (colon >= 0 && (host.IndexOf(':') == colon || host[colon - 1] == ']'))
        {
            if (!int.TryParse(host[(colon + 1)..], out port)) return false;
            host = host[..colon];
        }
        host = host.Trim('[', ']');
        return port is > 0 and < 65536 && Uri.CheckHostName(host) != UriHostNameType.Unknown;
    }

    private async Task Open(Host host)
    {
        while (!_shut.IsCancellationRequested)
        {
            TcpClient caller;
            try { caller = await _listener.AcceptTcpClientAsync(_shut.Token).ConfigureAwait(false); }
            catch (SocketException) { continue; } // They hung up first.
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { break; }
            if (_answering.Wait(0)) _ = Answer(host, caller);
            else caller.Dispose();
        }
    }

    private async Task Answer(Host host, TcpClient caller)
    {
        try
        {
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(_shut.Token);
            patience.CancelAfter(TimeSpan.FromSeconds(8));
            host.Accept(await TlsLink.Answer(caller, _certificate, patience.Token).ConfigureAwait(false));
        }
        // Whatever went wrong it was one caller, and the door stays open for the rest.
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or InvalidOperationException or System.Security.Authentication.AuthenticationException or SocketException or CryptographicException)
        {
            caller.Dispose();
        }
        finally { _answering.Release(); }
    }

    private static X509Certificate2 Certificate(string path)
    {
        if (!File.Exists(path))
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var made = new CertificateRequest("CN=shadows", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddYears(50));
            Secret.Write(path, made.Export(X509ContentType.Pkcs12));
        }
        return X509CertificateLoader.LoadPkcs12FromFile(path, null);
    }
}

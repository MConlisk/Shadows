using System.Runtime.InteropServices;

namespace Shadows.Net;

/// <summary>
/// Hears the system ask the program to stop, by Ctrl+C, a closed terminal, signing out or shutting down, so that it can
/// save first. Make it before whatever has saving to do, so that it is the last to go.
/// </summary>
public sealed class StopRequest : IDisposable
{
    /// <summary>Windows ends the program once it is answered, so the answer waits for the saving, for as long as Windows will.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);

    private readonly ManualResetEventSlim _asked = new(), _done = new();
    private readonly PosixSignalRegistration[] _heard;

    public StopRequest() => _heard = [.. new[] { PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP }.Select(s => PosixSignalRegistration.Create(s, Hear))];

    public bool IsAsked => _asked.IsSet;

    public void Ask() => _asked.Set();

    public void Wait() => _asked.Wait();

    public void Dispose()
    {
        _done.Set();
        foreach (var signal in _heard) signal.Dispose();
    }

    private void Hear(PosixSignalContext signal)
    {
        signal.Cancel = true;
        _asked.Set();
        _done.Wait(Patience);
    }
}

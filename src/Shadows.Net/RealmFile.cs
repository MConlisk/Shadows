using System.Globalization;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net;

/// <summary>
/// A realm kept in a file, or with no path, one that is never kept. Never overwrites a save it could not read, or one of a
/// world that is over, and never lets two hosts write to the same one.
/// </summary>
public sealed class RealmFile : IDisposable
{
    private readonly string? _path;
    private readonly Func<Realm> _begin;
    private readonly int _roomy;
    private readonly FileStream? _held;

    public bool IsKept => _path is not null;

    /// <param name="roomy">Columns of land worth keeping ready. More players need more.</param>
    /// <exception cref="IOException">Something else has it open.</exception>
    public RealmFile(string? path, Func<Realm>? begin = null, int roomy = Lands.Roomy)
    {
        (_path, _begin, _roomy) = (path is null ? null : Path.GetFullPath(path), begin ?? (() => new Realm(Realm.NewSeed(), roomy: roomy)), roomy);
        if (_path is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        try { _held = new FileStream(_path + ".open", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (IOException e) { throw new IOException("That world is already open in another window or by a server.", e); }
    }

    public (Realm Realm, string? Trouble) Open()
    {
        if (!File.Exists(_path)) return (_begin(), null);
        try
        {
            Realm realm;
            using (var from = File.OpenRead(_path)) realm = SavedRealm.Read(from, _roomy);
            // There is nothing more to do in one that is over.
            return realm.Ending.IsOver ? (_begin(), $"The last world is over, and a new one has begun. The old one is kept as {SetAside("over")}.") : (realm, null);
        }
        catch (InvalidDataException e) { return (_begin(), $"{e.Message} It is kept as {SetAside("unread")}, and a new world is open."); }
    }

    /// <summary>Moves the save out of the way, and says what it is called now.</summary>
    private string SetAside(string why)
    {
        var aside = $"{_path}.{DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}.{why}";
        File.Move(_path!, aside);
        return Path.GetFileName(aside);
    }

    public void Save(Realm realm)
    {
        if (_path is null) return;
        // Written beside and then swapped in, so losing power halfway leaves the old save whole.
        var beside = _path + ".new";
        using (var to = File.Create(beside))
        {
            SavedRealm.Write(to, realm);
            to.Flush(flushToDisk: true);
        }
        File.Move(beside, _path, overwrite: true);
    }

    public void Dispose() => _held?.Dispose();
}

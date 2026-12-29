using System.Globalization;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Look;
using Shadows.Net;

namespace Shadows.Game;

/// <summary>What the game remembers about whoever plays it, in a folder of their own. The key in it is who they are everywhere.</summary>
internal sealed class Profile : IDisposable
{
    private readonly string _settings;

    public Profile(string folder)
    {
        Directory.CreateDirectory(folder);
        (Folder, _settings) = (folder, Path.Combine(folder, "settings.txt"));
        Me = Identity.Keep(Path.Combine(folder, "me.key"));
        Known = new KnownHosts(Path.Combine(folder, "known-hosts.txt"));
        var said = File.Exists(_settings)
            ? File.ReadLines(_settings).Select(l => l.Split('=', 2)).Where(l => l.Length == 2).GroupBy(l => l[0].Trim()).ToDictionary(g => g.Key, g => g.Last()[1].Trim())
            : [];
        // Not the name on the computer's account, which would show it to strangers. This can be changed before anyone sees it.
        Name = Realm.CleanName(said.GetValueOrDefault("name")) ?? $"Walker {Random.Shared.Next(100, 1000)}";
        Address = said.GetValueOrDefault("address") ?? "";
        Mode = Enum.TryParse<Mode>(said.GetValueOrDefault("mode"), ignoreCase: true, out var mode) && Enum.IsDefined(mode) ? mode : Mode.Normal;
        Looks = ulong.TryParse(said.GetValueOrDefault("looks"), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) && Core.Play.Looks.TryRead(code, out var looks) ? looks : null;
        Shows = Shows.Read(said.GetValueOrDefault("screen"));
        IsWindowed = said.GetValueOrDefault("windowed") == "yes";
    }

    public static string UsualFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shadows");

    public string Folder { get; }
    public Identity Me { get; }
    public KnownHosts Known { get; }
    public string HostKeyPath => Path.Combine(Folder, "host.key");

    /// <summary>One world of your own for each mode, so trying the other costs nothing.</summary>
    public string WorldPath(Mode mode) => Path.Combine(Folder, mode == Mode.Hardcore ? "hardcore.sav" : "world.sav");
    public string Name { get; private set; }
    /// <summary>The last host joined.</summary>
    public string Address { get; private set; }

    /// <summary>Which of your own worlds you last played in.</summary>
    public Mode Mode { get; private set; }

    /// <summary>How you last chose to look, for the next world you walk into. Null if you never have.</summary>
    public Looks? Looks { get; private set; }

    /// <summary>What you have on the screen over the world.</summary>
    public Shows Shows { get; private set; }

    /// <summary>Whether the game is in a window. To begin with it has the whole screen.</summary>
    public bool IsWindowed { get; private set; }

    public void RememberWindow(bool isWindowed)
    {
        IsWindowed = isWindowed;
        Write();
    }

    public void Remember(Shows shows)
    {
        Shows = shows;
        Write();
    }

    public void Remember(string name, string address, Mode mode)
    {
        (Name, Address, Mode) = (name, address, mode);
        Write();
    }

    public void Remember(Looks looks)
    {
        Looks = looks;
        Write();
    }

    /// <summary>What was seen of a world the last time it was visited.</summary>
    /// <param name="isMine">Whether the world is on this computer. No other host can pass one off as yours.</param>
    public Recollection Recall(ulong world, bool isMine)
    {
        try
        {
            using var from = File.OpenRead(SeenPath(world, isMine));
            return Recollection.Read(from);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { return new Recollection(); } // It will all be seen again.
    }

    public void Keep(Recollection seen, ulong world, bool isMine)
    {
        var path = SeenPath(world, isMine);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var to = File.Create(path + ".new")) seen.Write(to);
            File.Move(path + ".new", path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Only a convenience.
    }

    private string SeenPath(ulong world, bool isMine) => Path.Combine(Folder, "seen", $"{NameOf(world, isMine)}.map");

    /// <summary>Where the pictures on your cards of a world are.</summary>
    public string CardsPath(ulong world, bool isMine) => Path.Combine(Folder, "cards", NameOf(world, isMine));

    private static string NameOf(ulong world, bool isMine) => $"{(isMine ? "mine" : "theirs")}-{world:x16}";

    private void Write()
    {
        try { File.WriteAllLines(_settings, [$"name={Name}", $"address={Address}", $"mode={Mode}", $"screen={Shows}", $"windowed={(IsWindowed ? "yes" : "no")}", .. Looks is { } looks ? new[] { $"looks={looks.Code:X}" } : []]); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Only a convenience.
    }

    public void Dispose() => Me.Dispose();
}

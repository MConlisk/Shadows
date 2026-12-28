using System.Globalization;
using Shadows.Core.Play;

namespace Shadows.Game;

/// <summary>
/// The one world on this computer, or with no path, a world that is never kept. Never overwrites a save it could not read.
/// </summary>
internal sealed class SaveFile(string? path, Func<SavedGame.Loaded> begin)
{
    public (SavedGame.Loaded World, string? Trouble) Open()
    {
        if (!File.Exists(path)) return (begin(), null);
        try
        {
            using var from = File.OpenRead(path);
            return (SavedGame.Read(from), null);
        }
        catch (InvalidDataException e)
        {
            var aside = $"{path}.{DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}.unread";
            File.Move(path, aside);
            return (begin(), $"{e.Message} It is kept as {Path.GetFileName(aside)}, and a new world is open.");
        }
    }

    public void Save(SavedGame.Loaded world)
    {
        if (path is null) return;
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { } folder) Directory.CreateDirectory(folder);
        // Written beside and then swapped in, so losing power halfway leaves the old save whole.
        var beside = path + ".new";
        using (var to = File.Create(beside)) SavedGame.Write(to, world.Seed, world.Edits, world.Claims, world.Journey);
        File.Move(beside, path, overwrite: true);
    }
}

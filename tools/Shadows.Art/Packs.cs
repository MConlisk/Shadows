using System.IO.Compression;

namespace Shadows.Art;

/// <summary>
/// The art packs, as they were bought or found: a folder of zip files that nobody has to unpack. A picture is asked for by
/// the end of its path, as much of it as it takes to tell it from any other.
/// </summary>
internal sealed class Packs : IDisposable
{
    private readonly List<ZipArchive> _zips = [];
    private readonly List<(string Path, ZipArchiveEntry Entry)> _entries = [];
    private readonly Dictionary<string, Ink> _read = [];

    public Packs(string folder)
    {
        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.zip").Order())
            {
                var zip = ZipFile.OpenRead(file);
                _zips.Add(zip);
                foreach (var entry in zip.Entries)
                    if (entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !entry.FullName.Contains("__MACOSX")) _entries.Add(("/" + entry.FullName.Replace('\\', '/'), entry));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Count => _zips.Count;

    public Ink this[string name]
    {
        get
        {
            if (_read.TryGetValue(name, out var known)) return known;
            var ending = $"/{name}.png";
            var found = new List<(string Path, ZipArchiveEntry Entry)>();
            foreach (var entry in _entries) if (entry.Path.EndsWith(ending, StringComparison.OrdinalIgnoreCase)) found.Add(entry);
            // Two packs can have the very same picture in them, and then it doesn't matter which.
            if (found.Count == 0) throw new ArtException($"None of the packs has a picture called {name}.");
            var (crc, length) = (found[0].Entry.Crc32, found[0].Entry.Length);
            var clash = false;
            foreach (var entry in found) if (entry.Entry.Crc32 != crc || entry.Entry.Length != length) { clash = true; break; }
            if (clash) throw new ArtException($"There is more than one picture called {name}: {string.Join(", ", found.Select(f => f.Path))}.");
            using var from = found[0].Entry.Open();
            using var file = new MemoryStream();
            from.CopyTo(file);
            return _read[name] = Ink.Read(file.ToArray());
        }
    }

    public void Dispose()
    {
        foreach (var zip in _zips) zip.Dispose();
    }
}

/// <summary>Something about the packs isn't as it has to be.</summary>
internal sealed class ArtException(string what) : Exception(what);

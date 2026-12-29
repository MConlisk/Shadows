using Shadows.Art;

// Makes the pictures that the game is drawn with out of the art packs. The packs belong to the people who drew them, and
// may go into a game but not be handed on by themselves, so neither they nor what comes out of here is in the repository.
//
//     dotnet run --project tools/Shadows.Art -- [folder of zip files] [where to put it all]

var from = args.Length > 0 ? args[0] : "art";
var to = args.Length > 1 ? args[1] : "src/Shadows.Game/Assets/Art";
if (!Directory.Exists(from))
{
    Console.Error.WriteLine($"There is no folder called {Path.GetFullPath(from)}. Put the art packs in it, as the zip files they came in.");
    return 1;
}
try
{
    using var packs = new Packs(from);
    Directory.CreateDirectory(to);
    Console.WriteLine($"{packs.Count} packs.");
    foreach (var (kind, gather) in new (string, Action<Packs, Atlas>)[] { ("land", Scenery.Gather), ("life", Life.Gather), ("glass", Panes.Gather) })
    {
        var atlas = new Atlas(2048);
        gather(packs, atlas);
        var (picture, list) = atlas.Lay();
        File.WriteAllBytes(Path.Combine(to, $"{kind}.png"), picture.ToPng());
        File.WriteAllText(Path.Combine(to, $"{kind}.txt"), list);
        Console.WriteLine($"All of the {kind} is {picture.Wide} by {picture.Tall}.");
    }
    var (people, layers) = Folk.Gather(packs);
    File.WriteAllBytes(Path.Combine(to, "people.bin"), people);
    // To look at, if anybody asks: every one of the layers as a picture.
    if (args.Length > 2) foreach (var (name, sheet) in layers) File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(args[2]).FullName, name.Replace('/', '-') + ".png"), sheet.ToPng());
    Console.WriteLine($"People are put together from {layers.Count} layers, in {people.Length / 1024} KB.");
    return 0;
}
catch (ArtException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

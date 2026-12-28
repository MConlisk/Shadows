using Shadows.Core.Dimensions;
using Shadows.Game;

// Shadows                              your world, saved in your own folder
// Shadows --save <file>                a world kept somewhere else
// Shadows --visit <combination> [x]    look at any dimension, with plenty to build with; nothing is saved
// Shadows --example [clicks]           somebody else's stronghold, or its echo up to five clicks away; nothing is saved
var home = DimensionId.Parse("3802-7987-7777");

if (args.Contains("--example"))
{
    var clicks = int.TryParse(After("--example"), out var away) ? Math.Clamp(away, 0, 15) : 0;
    return Play(new SaveFile(null, () => Beginnings.Example(home, clicks)));
}
if (After("--visit") is { } visit)
{
    if (!DimensionId.TryParse(visit, out var place))
    {
        Console.Error.WriteLine($"'{visit}' is not a combination. One looks like 3802-7987-7777: twelve digits, each 0 to 9 or A to F.");
        return 2;
    }
    return Play(new SaveFile(null, () => Beginnings.New(place, int.TryParse(After(visit), out var x) ? x : 40, plenty: true)));
}
var path = After("--save") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shadows", "world.sav");
return Play(new SaveFile(path, () => Beginnings.New(home, 40, plenty: false)));

static int Play(SaveFile file)
{
    using var game = new ShadowsGame(file);
    game.Run();
    return 0;
}

string? After(string option)
{
    var at = Array.IndexOf(args, option);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

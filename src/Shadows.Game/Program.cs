using Shadows.Core.Dimensions;
using Shadows.Game;

// Shadows                              your world, saved in your own folder
// Shadows --save <file>                a world kept somewhere else
// Shadows --visit <combination> [x]    look at any dimension; nothing is saved
var visit = After("--visit");
var place = DimensionId.Parse("3802-7987-7777");
if (visit is not null && !DimensionId.TryParse(visit, out place))
{
    Console.Error.WriteLine($"'{visit}' is not a combination. One looks like 3802-7987-7777: twelve digits, each 0 to 9 or A to F.");
    return 2;
}
var x = visit is not null && int.TryParse(After(visit), out var column) ? column : 40;
var path = visit is not null
    ? null
    : After("--save") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shadows", "world.sav");

using var game = new ShadowsGame(new SaveFile(path, place, x));
game.Run();
return 0;

string? After(string option)
{
    var at = Array.IndexOf(args, option);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game;
using Shadows.Game.Screens;
using Shadows.Net;

// Shadows                              the title screen
//
// Straight into a world, without it:
//   --alone                            your own world
//   --host [port]                      your own world, with others let in
//   --join <address[:port]>            someone else's
//   --visit <code> [column]            any dimension, with plenty to build with; nothing is kept
//   --yard                             a house full of buildings that move, and parts to make more; nothing is kept
//   --darkness                         beside the heart of the darkness, armed to fight it; nothing is kept
//   --ruin <kind>                      outside a fountain, shrine, watchtower, mine, fortress or hold, armed; nothing is kept
//   --raided                           at home, just before bandits come; nothing is kept
//   --worn <rounds>                    at home, in what that many rounds of the darkness have left of it; nothing is kept
//   --corrupted                        with --ruin or --raided: the darkness has got to it first. With --worn: it is about to take the town
//   --example [steps]                  somebody else's stronghold, or its echo up to five steps away; nothing is kept
//
// Along with those:
//   --mode <normal|hardcore>           which of your own worlds; or for a new world file, what it will be
//   --seed <number>                    what a new world file is made from; the same number makes the same land
//   --name <name>  --password <words>  --save <world file>
//   --window                           in a window, and not over the whole screen
//   --profile <folder>                 be someone else: another key, name and world, so two can play on one computer
using var profile = new Profile(After("--profile") ?? Profile.UsualFolder);
if (After("--name") is { } name)
{
    if (Realm.CleanName(name) is not { } clean) return Refuse("A name needs letters or numbers in it.");
    profile.Remember(clean, profile.Address, profile.Mode);
}
var password = After("--password");
var mode = profile.Mode;
if (After("--mode") is { } asked && (!Enum.TryParse(asked, ignoreCase: true, out mode) || !Enum.IsDefined(mode))) return Refuse("The mode has to be normal or hardcore.");
var seed = Realm.NewSeed();
if (After("--seed") is { } chosenSeed && !ulong.TryParse(chosenSeed, out seed)) return Refuse("The seed has to be a whole number.");
RealmFile Mine() => new(After("--save") ?? profile.WorldPath(mode), () => new Realm(seed, mode: mode));
Func<Sitting>? sit = null;

if (args.Contains("--example"))
{
    var clicks = int.TryParse(After("--example"), out var away) ? Math.Clamp(away, 0, DimensionId.HalfWay) : 0;
    sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.Example(Town.Dimension, clicks, mode)), profile);
}
else if (args.Contains("--darkness")) sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.Dark(mode)), profile);
else if (args.Contains("--yard")) sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.Works(Town.Dimension, mode)), profile);
else if (After("--ruin") is { } ruin)
{
    if (!Enum.TryParse<SiteKind>(ruin, ignoreCase: true, out var kind) || !Enum.IsDefined(kind)) return Refuse($"There is no such thing as a '{ruin}'.");
    sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.Ruin(kind, mode, args.Contains("--corrupted"))), profile);
}
else if (args.Contains("--raided")) sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.Raided(profile.Name, mode, args.Contains("--corrupted"))), profile);
else if (After("--worn") is { } worn)
{
    if (!int.TryParse(worn, out var rounds) || rounds is < 0 or > 5) return Refuse("The number of rounds has to be from 0 to 5.");
    sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.Worn(rounds, mode, args.Contains("--corrupted"))), profile);
}
else if (After("--visit") is { } visit)
{
    if (!DimensionId.TryParse(visit, out var place)) return Refuse($"'{visit}' is not a place.");
    sit = () => Sitting.Here(new RealmFile(null, () => Beginnings.At(place, int.TryParse(After(visit), out var x) ? x : 40, mode)), profile);
}
else if (After("--join") is { } address)
{
    if (!Door.TryParse(address, out var host, out var port)) return Refuse($"'{address}' is not an address.");
    sit = () => Sitting.There(host, port, profile, password);
}
else if (args.Contains("--host"))
{
    var port = int.TryParse(After("--host"), out var chosen) ? chosen : Door.UsualPort;
    if (port is < 1 or > 65535) return Refuse("The port has to be a number from 1 to 65535.");
    sit = () => Sitting.Here(Mine(), profile, port, password);
}
else if (args.Contains("--alone") || args.Contains("--save")) sit = () => Sitting.Here(Mine(), profile);

using var stop = new StopRequest();
using var game = new ShadowsGame(profile, stop, shell => sit is null ? new TitleScreen(shell) : PlayScreen.Open(shell, sit), args.Contains("--window"));
game.Run();
return 0;

static int Refuse(string why)
{
    Console.Error.WriteLine(why);
    return 2;
}

string? After(string option)
{
    var at = Array.IndexOf(args, option);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

using System.Net.Sockets;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Net;

const string Usage = """
    Shadows.Server keeps a world open for others to join.

      --world <file>       the world to keep (world.sav)
      --mode <mode>        what a new world is: normal, or hardcore, where people drop everything they carry when
                           they fall and strongholds can be broken into. A world stays what it was made (normal)
      --port <number>      where players join (7432)
      --password <words>   what they must know to come in; or set SHADOWS_PASSWORD, which other people on the machine can't see
      --players <number>   how many may be here at once (16)

    While it runs you can type: players, say <words>, kick <name>, save, stop
    """;

string[] options = ["--world", "--mode", "--port", "--password", "--players"];
var given = new Dictionary<string, string>();
for (var n = 0; n < args.Length; n += 2)
{
    if (!options.Contains(args[n]) || n + 1 == args.Length)
    {
        Console.WriteLine(Usage);
        return args[n] is "--help" or "-h" ? 0 : 2;
    }
    given[args[n]] = args[n + 1];
}
if (!int.TryParse(given.GetValueOrDefault("--port", $"{Door.UsualPort}"), out var port) || port is < 1 or > 65535) return Refuse("The port has to be a number from 1 to 65535.");
if (!int.TryParse(given.GetValueOrDefault("--players", "16"), out var most) || most is < 1 or > 200) return Refuse("The number of players has to be from 1 to 200.");
if (!Enum.TryParse<Mode>(given.GetValueOrDefault("--mode", "normal"), ignoreCase: true, out var mode) || !Enum.IsDefined(mode)) return Refuse("The mode has to be normal or hardcore.");
var world = Path.GetFullPath(given.GetValueOrDefault("--world", "world.sav"));
var password = given.GetValueOrDefault("--password") ?? Environment.GetEnvironmentVariable("SHADOWS_PASSWORD");

// Stopped any way but by pulling the plug, it saves first.
using var stop = new StopRequest();
try
{
    // Room for everyone's surroundings at once, and what echoes into them.
    const int Roomy = 40_000;
    using var keeper = new Keeper(new RealmFile(world, () => new Realm(roomy: Roomy, mode: mode), Roomy), new HostRules { Password = string.IsNullOrEmpty(password) ? null : password, MostPlayers = most }, port, world + ".key");
    if (keeper.TakeTrouble() is { } trouble) Log(trouble);
    keeper.Logged += Log;
    if (given.ContainsKey("--mode") && keeper.Mode != mode) Log($"This world was made {Word(keeper.Mode)} and stays that way. For a {Word(mode)} one, give --world a new file.");
    keeper.Start();
    Log($"{world}, a {Word(keeper.Mode)} world, is open on port {keeper.Port}, {(string.IsNullOrEmpty(password) ? "to anyone who can reach it" : "to anyone with the password")}.");
    foreach (var address in Door.LocalAddresses()) Log($"On this network, join at {address}{(port == Door.UsualPort ? "" : $":{port}")}");
    new Thread(() => Listen(keeper, stop)) { IsBackground = true }.Start();
    stop.Wait();
    Log("Saving and closing.");
}
catch (SocketException e) { return Refuse($"Port {port} can't be used: {e.Message}."); }
catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Refuse(e.Message); }
return 0;

static void Listen(Keeper keeper, StopRequest stop)
{
    // With nobody at the keyboard, as when a machine starts it by itself, this simply ends.
    while (Console.ReadLine() is { } line)
    {
        var (word, rest) = line.Trim().Split(' ', 2) is [var first, var second] ? (first, second.Trim()) : (line.Trim(), "");
        switch (word.ToLowerInvariant())
        {
            case "": break;
            case "players": keeper.Do(h => Log(h.Players == 0 ? "Nobody is here." : string.Join(", ", h.Realm.Here.Select(t => t.Name)))); break;
            case "say" when rest.Length > 0: keeper.Do(h => h.Announce(rest)); break;
            case "kick" when rest.Length > 0: keeper.Do(h => { if (!h.Kick(rest)) Log($"Nobody called {rest} is here."); }); break;
            case "save": keeper.Save(); break;
            case "stop": stop.Ask(); return;
            default: Log("You can type: players, say <words>, kick <name>, save, stop"); break;
        }
    }
}

static string Word(Mode mode) => mode.ToString().ToLowerInvariant();

static int Refuse(string why)
{
    Console.Error.WriteLine(why);
    return 1;
}

static void Log(string line) => Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {line}");

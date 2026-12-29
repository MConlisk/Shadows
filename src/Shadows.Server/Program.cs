using System.Net.Sockets;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Net;

const string Usage = """
    Shadows.Server keeps a world open for others to join.

      --world <file>       the world to keep (world.sav)
      --mode <mode>        what a new world is: normal, or hardcore, where people drop everything they carry when
                           they fall and strongholds can be broken into. A world stays what it was made (normal)
      --seed <number>      what a new world is made from. The same number makes the same land (any number at all)
      --port <number>      where players join (7432)
      --password <words>   what they must know to come in; or set SHADOWS_PASSWORD, which other people on the machine can't see
      --players <number>   how many may be here at once (16)

    While it runs you can type: players, say <words>, kick <name>, save, stop
    A world never ends. For another one, give --world a new file.
    """;

string[] options = ["--world", "--mode", "--seed", "--port", "--password", "--players"];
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
ulong? seed = null;
if (given.TryGetValue("--seed", out var chosen))
{
    if (!ulong.TryParse(chosen, out var number)) return Refuse("The seed has to be a whole number.");
    seed = number;
}
var world = Path.GetFullPath(given.GetValueOrDefault("--world", "world.sav"));
var password = given.GetValueOrDefault("--password") ?? Environment.GetEnvironmentVariable("SHADOWS_PASSWORD");

// Stopped any way but by pulling the plug, it saves first.
using var stop = new StopRequest();
try
{
    // Room for everyone's surroundings at once, and what echoes into them.
    const int Roomy = 40_000;
    using var keeper = new Keeper(new RealmFile(world, () => new Realm(seed ?? Realm.NewSeed(), roomy: Roomy, mode: mode), Roomy), new HostRules { Password = string.IsNullOrEmpty(password) ? null : password, MostPlayers = most }, port, world + ".key");
    if (keeper.TakeTrouble() is { } trouble) Log(trouble);
    keeper.Logged += Log;
    if (given.ContainsKey("--mode") && keeper.Mode != mode) Log($"This world was made {Word(keeper.Mode)} and stays that way. For a {Word(mode)} one, give --world a new file.");
    keeper.Start();
    Log($"{world}, a {Word(keeper.Mode)} world, is open on port {keeper.Port}, {(string.IsNullOrEmpty(password) ? "to anyone who can reach it" : "to anyone with the password")}.");
    foreach (var address in Door.LocalAddresses()) Log($"On this network, join at {address}{(port == Door.UsualPort ? "" : $":{port}")}");
    // With nobody at the keyboard, as when a machine starts it by itself, this simply ends.
    new Thread(new Talk(stop, keeper).Listen) { IsBackground = true }.Start();
    while (!stop.IsAsked) Thread.Sleep(50);
    Log("Saving and closing.");
}
catch (SocketException e) { return Refuse($"Port {port} can't be used: {e.Message}."); }
catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Refuse(e.Message); }
return 0;

static string Word(Mode mode) => mode.ToString().ToLowerInvariant();

static int Refuse(string why)
{
    Console.Error.WriteLine(why);
    return 1;
}

static void Log(string line) => Talk.Log(line);

/// <summary>Whoever is at the keyboard of the server, and what they ask of it.</summary>
internal sealed class Talk(StopRequest stop, Keeper keeper)
{
    public static void Log(string line) => Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {line}");

    public void Listen()
    {
        while (Console.ReadLine() is { } line)
        {
            var (word, rest) = line.Trim().Split(' ', 2) is [var first, var second] ? (first, second.Trim()) : (line.Trim(), "");
            if (word.Length == 0) continue;
            if (word.Equals("stop", StringComparison.OrdinalIgnoreCase))
            {
                stop.Ask();
                return;
            }
            Do(word.ToLowerInvariant(), rest);
        }
    }

    private void Do(string word, string rest)
    {
        switch (word)
        {
            case "players": keeper.Do(h => Log(h.Players == 0 ? "Nobody is here." : string.Join(", ", h.Realm.Here.Select(t => t.Name)))); break;
            case "say" when rest.Length > 0: keeper.Do(h => h.Announce(rest)); break;
            case "kick" when rest.Length > 0: keeper.Do(h => { if (!h.Kick(rest)) Log($"Nobody called {rest} is here."); }); break;
            case "save": keeper.Save(); break;
            default: Log("You can type: players, say <words>, kick <name>, save, stop"); break;
        }
    }
}

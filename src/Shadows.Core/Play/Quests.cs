using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Something a villager wants done, and what they give for it.</summary>
/// <param name="Beast">What to hunt, or null if it is something to gather.</param>
/// <param name="Tile">What to gather, or <see cref="Tile.Air"/>.</param>
/// <param name="Far">A hunt only counts this many clicks or more from the town.</param>
/// <param name="Land">Columns added to each side of the player's claim.</param>
public sealed record Quest(BeastKind? Beast, Tile Tile, int Count, int Far, int Land, int Lamps)
{
    public Trade From => Beast is null ? Trade.Gathering : Trade.Hunting;

    /// <summary>What whoever does it learns from it.</summary>
    public int Experience => 20 + 5 * Land;
}

/// <summary>What one player has promised to do. The town is where their land comes from: each quest done makes it wider.</summary>
public sealed class QuestLog
{
    /// <summary>As many as anyone may take on at once.</summary>
    public const int Most = 3;
    public const int OffersEach = 3;

    private readonly List<(Quest Quest, int Slain)> _taken = [];
    private ulong _offerWorld;
    private string? _offerPlayer;
    private Trade _offerFrom;
    private int _offerFinished = -1;
    private IReadOnlyList<Quest>? _offers;

    public IReadOnlyList<(Quest Quest, int Slain)> Taken => _taken;

    /// <summary>Goes up whenever anything here does, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    /// <summary>Quests finished, ever. What is asked grows with it, and so does what is given.</summary>
    public int Finished { get; private set; }

    /// <summary>How far along a quest is. Hunts are counted as they happen; gathering is whatever is in the pack now.</summary>
    public static int Progress(Quest quest, int slain, Pack pack) => Math.Min(quest.Count, quest.Beast is null ? pack[quest.Tile] : slain);

    /// <summary>
    /// What a villager has for this player today. Worked out from the seed of the world, the player's name and how much they
    /// have done, so it is the same on their screen as on the server, and stays put until they finish something.
    /// </summary>
    public IReadOnlyList<Quest> Offers(ulong world, string player, Trade from)
    {
        // The screen asks again every frame while somebody talks, and the answer only changes when a quest is handed in.
        if (_offers is not null && _offerFinished == Finished && _offerFrom == from && _offerWorld == world && _offerPlayer == player) return _offers;
        if (from is Trade.Lore or Trade.Insurance)
        {
            _offers = [];
            (_offerWorld, _offerPlayer, _offerFrom, _offerFinished) = (world, player, from, Finished);
            return _offers;
        }
        var seed = unchecked(14695981039346656037UL ^ world * 0x9E3779B97F4A7C15UL);
        foreach (var letter in player) seed = unchecked((seed ^ letter) * 1099511628211UL);
        int Roll(int slot, int what, int sides) => (int)(Noise.Hash(seed, Finished, (int)from * 16 + slot, what) % (uint)sides);

        var tier = Finished / 2;
        var offers = new List<Quest>();
        var known = from == Trade.Hunting ? Math.Min(Hunted.Length, 3 + tier / 2) : Math.Min(Gathered.Length, 3 + tier);
        var first = Roll(0, 0, known);
        for (var slot = 0; slot < OffersEach; slot++)
        {
            // Never the same thing twice, so there is always a choice.
            var n = (first + slot) % known;
            if (from == Trade.Hunting)
            {
                var far = tier < 2 ? 0 : Math.Min(60, 3 * (tier - 1) + Roll(slot, 1, 4));
                offers.Add(new Quest(Hunted[n], Tile.Air, Math.Min(12, 3 + tier / 2 + Roll(slot, 2, 3)), far, Math.Min(12, 4 + n / 2 + far / 8), 2 + tier / 3));
            }
            else
            {
                var (tile, few) = Gathered[n];
                offers.Add(new Quest(null, tile, few + few * Math.Min(tier, 12) / 6 + Roll(slot, 3, 3), 0, Math.Min(10, 3 + n / 2 + tier / 4), 2 + tier / 3));
            }
        }
        _offers = offers;
        (_offerWorld, _offerPlayer, _offerFrom, _offerFinished) = (world, player, from, Finished);
        return _offers;
    }

    internal bool TryTake(Quest quest)
    {
        if (_taken.Count >= Most || _taken.Exists(t => t.Quest == quest)) return false;
        _taken.Add((quest, 0));
        Changes++;
        return true;
    }

    internal bool TryGiveUp(int which)
    {
        if (which < 0 || which >= _taken.Count) return false;
        _taken.RemoveAt(which);
        Changes++;
        return true;
    }

    /// <summary>Counts one beast brought down. Returns whether anybody had asked for it.</summary>
    internal bool Slew(BeastKind kind, int clicksFromTown)
    {
        var counted = false;
        for (var n = 0; n < _taken.Count; n++)
        {
            var (quest, slain) = _taken[n];
            if (quest.Beast != kind || clicksFromTown < quest.Far || slain >= quest.Count) continue;
            _taken[n] = (quest, slain + 1);
            counted = true;
            Changes++;
        }
        return counted;
    }

    /// <summary>Hands in one finished quest, if there is one from this villager, and takes what was gathered for it.</summary>
    internal Quest? HandIn(Trade to, Pack pack)
    {
        var n = _taken.FindIndex(t => t.Quest.From == to && Progress(t.Quest, t.Slain, pack) >= t.Quest.Count);
        if (n < 0) return null;
        var quest = _taken[n].Quest;
        if (quest.Beast is null) pack.TryTake(quest.Tile, quest.Count);
        _taken.RemoveAt(n);
        Finished++;
        Changes++;
        return quest;
    }

    /// <summary>Puts back what a save or a server says. False if it can't be true.</summary>
    internal bool Restore(int finished, IEnumerable<(Quest Quest, int Slain)> taken)
    {
        var list = taken.ToList();
        if (finished < 0 || list.Count > Most || list.Exists(t => t.Slain < 0 || t.Slain > t.Quest.Count || t.Quest.Count is < 1 or > 1000 || t.Quest.Land is < 1 or > 64 || t.Quest.Lamps is < 1 or > 1000 || t.Quest.Far is < 0 or > DimensionId.Furthest)) return false;
        if (list.Exists(t => t.Quest.Beast is { } kind ? !Enum.IsDefined(kind) : !t.Quest.Tile.IsPlaceable())) return false;
        Finished = finished;
        _taken.Clear();
        _taken.AddRange(list);
        return true;
    }

    /// <summary>In the order they come up.</summary>
    private static readonly BeastKind[] Hunted = [BeastKind.Snail, BeastKind.Slime, BeastKind.Tusker, BeastKind.Wisp, BeastKind.Gloamhound, BeastKind.Husk, BeastKind.Skeleton, BeastKind.Ghast];
    private static readonly (Tile Tile, int Few)[] Gathered =
        [(Tile.Wood, 25), (Tile.Stone, 40), (Tile.Coal, 10), (Tile.Copper, 10), (Tile.Sand, 30), (Tile.Iron, 10), (Tile.Silver, 8), (Tile.Gold, 6), (Tile.Crystal, 5), (Tile.Umbrite, 4)];
}

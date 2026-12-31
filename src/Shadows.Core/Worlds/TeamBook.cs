namespace Shadows.Core.Worlds;

public enum TeamOutcome
{
    /// <summary>There was nothing to agree on: it is themselves, or a teammate, or they have asked already.</summary>
    Nothing,
    /// <summary>Now it is for the other one to say.</summary>
    Asked,
    Joined,
    /// <summary>The team has as many as it can.</summary>
    Full,
    /// <summary>Both are in teams already, and not the same one.</summary>
    Elsewhere,
}

/// <summary>
/// Who plays together. A team shares its land: whatever one of them has claimed, all of them can build on. Everyone is in
/// one team at most, and a team of one is no team.
///
/// Nobody can be put in a team by somebody else. Two people have to want it, and it makes no difference who asked first.
/// </summary>
public sealed class TeamBook
{
    /// <summary>The most there can be in one team.</summary>
    public const int Most = 8;

    private readonly Dictionary<string, List<string>> _teamOf = new(StringComparer.Ordinal);
    private readonly HashSet<(string From, string To)> _asks = [];

    /// <summary>Goes up with every change to a team, and every time somebody asks somebody.</summary>
    public int Changes { get; private set; }

    public IEnumerable<IReadOnlyList<string>> All => _teamOf.Values.Distinct();

    /// <summary>Everyone in a player's team, themselves too, whoever leads it first. Empty if they are on their own.</summary>
    public IReadOnlyList<string> Of(string player) => _teamOf.TryGetValue(player, out var team) ? team : [];

    /// <summary>Whether two people are teammates, or one and the same.</summary>
    public bool AreTogether(string one, string other) => one == other || (_teamOf.TryGetValue(one, out var team) && team.Contains(other));

    public bool HasAsked(string from, string to) => _asks.Contains((from, to));

    /// <summary>
    /// Says that someone would like to be in a team with someone else. If the other has said so already, then they are:
    /// whoever has no team joins the other's, and if neither has one, whoever asked first leads the new one.
    /// </summary>
    internal TeamOutcome Ask(string from, string to)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(from);
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        if (AreTogether(from, to)) return TeamOutcome.Nothing;
        var (mine, theirs) = (Of(from).Count, Of(to).Count);
        if (mine > 0 && theirs > 0) return TeamOutcome.Elsewhere;
        if (Math.Max(mine, theirs) >= Most) return TeamOutcome.Full;
        if (!_asks.Contains((to, from)))
        {
            if (!_asks.Add((from, to))) return TeamOutcome.Nothing;
            Changes++;
            return TeamOutcome.Asked;
        }
        var (host, newcomer) = mine > 0 ? (from, to) : (to, from);
        if (!_teamOf.TryGetValue(host, out var team)) _teamOf[host] = team = [host];
        team.Add(newcomer);
        _teamOf[newcomer] = team;
        Forget(newcomer);
        Changes++;
        return TeamOutcome.Joined;
    }

    /// <summary>Takes someone out of their team. When whoever leads it goes, whoever has been in it longest leads it next.</summary>
    internal bool Leave(string player)
    {
        if (!_teamOf.Remove(player, out var team)) return false;
        team.Remove(player);
        if (team.Count == 1) _teamOf.Remove(team[0]);
        Forget(player);
        Changes++;
        return true;
    }

    /// <summary>Drops whatever someone has asked, and been asked.</summary>
    internal void Forget(string player)
    {
        if (_asks.RemoveWhere(a => a.From == player || a.To == player) > 0) Changes++;
    }

    internal void Rename(string from, string to)
    {
        Forget(from);
        if (!_teamOf.Remove(from, out var team)) return;
        team[team.IndexOf(from)] = to;
        _teamOf[to] = team;
        Changes++;
    }

    /// <summary>Puts back a team from a save. False if it can't have been a real one.</summary>
    internal bool Restore(IReadOnlyList<string> team)
    {
        if (team.Count is < 2 or > Most || team.Distinct(StringComparer.Ordinal).Count() < team.Count || team.Any(p => string.IsNullOrWhiteSpace(p) || _teamOf.ContainsKey(p))) return false;
        List<string> kept = [.. team];
        foreach (var player in kept) _teamOf[player] = kept;
        Changes++;
        return true;
    }

    /// <summary>For a guest, who knows of no team but their own: takes the host's word for who is in it. Fewer than two is no team.</summary>
    internal bool Replace(IReadOnlyList<string> team)
    {
        _teamOf.Clear();
        Changes++;
        return team.Count < 2 || Restore(team);
    }
}

namespace Shadows.Art;

/// <summary>What is on the glass, between whoever plays and the land: boards to put things on, buttons, and how they are.</summary>
internal static class Panes
{
    public static void Gather(Packs packs, Atlas atlas)
    {
        var all = packs["HUD/Base-01"];
        atlas.Add("boards", all.Cut(16, 224, 48, 48));
        atlas.Add("paper", all.Cut(0, 0, 64, 64));
        foreach (var (n, colour) in new[] { "red", "blue", "green", "gold", "brown" }.Index()) atlas.Add($"plate/{colour}", all.Cut(243, 11 + 48 * n, 58, 26));
        atlas.Add("cell", all.Cut(323, 203, 26, 26));
        atlas.Add("globe", packs["Hp bar"]);
        atlas.Add("globe/health", packs["red bar"]);
        atlas.Add("globe/lower", packs["Blue bar"]);
        atlas.Add("globe/upper", packs["yellow bar"]);
    }
}

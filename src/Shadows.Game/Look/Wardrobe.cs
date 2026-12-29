using System.IO.Compression;
using Microsoft.Xna.Framework;
using Shadows.Core.Generation;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>What somebody is made of.</summary>
internal enum Flesh : byte { Own, Zombie, Ghost, Bones }

/// <summary>All there is to be seen of somebody.</summary>
/// <param name="Back">What else they have on their back: a layer of its own, or null.</param>
/// <param name="HasLantern">In the hand that hasn't got anything else in it.</param>
internal readonly record struct Guise(Looks Looks, Outfit Worn = default, Flesh Flesh = Flesh.Own, string? Back = null, bool HasLantern = false);

/// <summary>
/// Everything there is to wear and everybody there is to wear it, as layers that all go over one another. tools/Shadows.Art
/// makes them out of the art packs. Most of any layer is clear, so only the dots that aren't are kept. Those that are to be
/// dyed are in greys, and marked.
/// </summary>
internal sealed class Wardrobe
{
    /// <summary>One picture of somebody, and how many there are of those.</summary>
    public const int Wide = 80, Tall = 64, Across = 10, Down = 7;
    public const int SheetWide = Across * Wide, SheetTall = Down * Tall;
    private const byte Dyed = 254;
    /// <summary>Hats after this one leave the top of the head bare, and the first two of these tops are the only ones with something under them.</summary>
    private const int LastOnTop = (int)Hat.Winter, FirstDress = 3;

    private sealed record Layer(int[] At, Color[] Ink)
    {
        /// <summary>How far down it comes, in each column of each row of pictures.</summary>
        public Lazy<short[]> Low { get; } = new(() =>
        {
            var low = new short[SheetWide * Down];
            Array.Fill(low, (short)-1);
            foreach (var at in At) low[at / SheetWide / Tall * SheetWide + at % SheetWide] = (short)(at / SheetWide % Tall);
            return low;
        });
    }

    private static readonly Color[] HairColours = Colours("3a3236 6a4630 a4804a a84a28 d9742e eab454 f4e2a4 9c9ca6 efeff4 38a8a2 8a62cc d0405e");
    private static readonly Color[] Dyes = Colours("6a80a4 4a62bc 46a6c8 38a892 5ea458 a8bc4a ecc052 f09844 d8603e b43a46 da7490 9254ac 7a5e48 c0a074 e8e4d8 50505e");
    private static readonly Color Leather = new(150, 104, 70);

    private readonly Dictionary<string, Layer> _layers = [];
    private readonly Point[] _heads = new Point[2 * Across * Down];
    private readonly Color[] _skins;

    public Wardrobe()
    {
        using var r = new BinaryReader(new DeflateStream(Pieces.Open("people.bin"), CompressionMode.Decompress));
        for (var left = r.ReadInt32(); left > 0; left--)
        {
            var (name, many) = (r.ReadString(), r.ReadInt32());
            var layer = new Layer(new int[many], new Color[many]);
            for (var (n, at) = (0, 0); n < many; n++)
            {
                layer.At[n] = at += r.Read7BitEncodedInt();
                layer.Ink[n] = new Color(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            }
            _layers[name] = layer;
        }
        for (var n = 0; n < _heads.Length; n++) _heads[n] = new(r.ReadByte(), r.ReadByte());
        // Whatever there is most of, but for the outline.
        _skins = [.. Enumerable.Range(0, Looks.Skins).Select(n => this[$"m/skin/{n}"].Ink.Where(c => c.R + c.G + c.B > 180).GroupBy(c => c).MaxBy(g => g.Count())!.Key)];
        foreach (var (feature, painted) in new[] { (Feature.HairColour, HairColours.Length), (Feature.Cape, Dyes.Length) })
            if (painted != Looks.Choices(feature)) throw new InvalidOperationException($"There are {Looks.Choices(feature)} choices of {feature} and {painted} are painted.");
    }

    private Layer this[string name] => _layers.TryGetValue(name, out var layer) ? layer : throw new ArtMissingException($"layer called '{name}'");

    /// <summary>The middle of the top of somebody's head in one of the pictures.</summary>
    public Point HeadOf(Looks looks, int row, int column) => _heads[(looks[Feature.Figure] * Down + row) * Across + column];

    public Color SkinOf(Looks looks) => _skins[looks[Feature.Skin]];

    /// <summary>The colour of their sleeves.</summary>
    public static Color SleeveOf(Looks looks) => Dyes[looks[Feature.TopColour]];

    /// <summary>One of the colours a feature can be, or null for one that isn't a colour. A cape can also be none at all, and that is clear.</summary>
    public Color? ColourOf(Feature feature, int choice) => feature switch
    {
        Feature.Skin => _skins[choice],
        Feature.HairColour => HairColours[choice],
        Feature.HatColour or Feature.TopColour or Feature.LegsColour => Dyes[choice],
        Feature.Cape => choice == 0 ? Color.Transparent : Dyes[choice],
        _ => null,
    };

    /// <summary>All the pictures there are of somebody, dressed.</summary>
    /// <param name="metal">What their weapon looks like, if that isn't like whatever it is made of.</param>
    /// <param name="isOne">Only the first of them, by itself.</param>
    public Color[] Dress(in Guise guise, Color? metal = null, bool isOne = false)
    {
        var ink = new Color[isOne ? Wide * Tall : SheetWide * SheetTall];
        var (looks, worn, isRagged) = (guise.Looks, guise.Worn, guise.Flesh == Flesh.Zombie);
        var isHers = looks[Feature.Figure] == 1;
        var figure = isHers ? "f" : "m";
        var (top, legs, hat) = (looks[Feature.Top], looks[Feature.Legs], worn.Helm is null ? looks[Feature.Hat] : 0);

        if (looks[Feature.Cape] is > 0 and var cape) Put("cape", Dyes[cape]);
        if (guise.Back is { } back) Put(back);
        if (guise.HasLantern) Put("lantern");
        Put(guise.Flesh switch { Flesh.Zombie => "skin/zombie", Flesh.Ghost => "skin/ghost", Flesh.Bones => "skin/bones", _ => $"skin/{looks[Feature.Skin]}" });
        if (guise.Flesh != Flesh.Bones)
        {
            var (boots, hem) = (worn.Boots is { } shod ? Sheet.ColourOf(shod) : Leather, Dyes[looks[Feature.LegsColour]]);
            var isInDress = isHers && top >= FirstDress;
            // Trousers go into boots, and a long skirt over them.
            if (isHers && legs == 0) Put("boots", boots);
            if (!isInDress) Put($"legs/{legs}", hem);
            if (!isHers || legs != 0 && !isInDress) Put("boots", boots);
            Put($"top/{top}", Dyes[looks[Feature.TopColour]]);
            if (worn.Mail is { } mail)
            {
                Put("mail", Sheet.ColourOf(mail));
                Put("gloves", Sheet.ColourOf(mail));
            }
        }
        if (looks[Feature.Ears] == 1 && guise.Flesh == Flesh.Own) Put($"ears/{looks[Feature.Skin]}");
        var over = worn.Helm is { } helm ? HelmOf(helm) : hat is > 0 and <= LastOnTop ? $"hat/{hat}" : null;
        if (looks[Feature.Hair] is > 0 and var hair && guise.Flesh != Flesh.Bones) Put($"hair/{hair}", HairColours[looks[Feature.HairColour]], over is null ? null : this[$"{figure}/{over}"]);
        if (worn.Helm is { } head) Put(HelmOf(head), Sheet.ColourOf(head));
        else if (hat > 0) Put($"hat/{hat}", Dyes[looks[Feature.HatColour]]);
        if (worn.Held.AsGear is var (gear, grade) && NameOf(gear) is { } tool) Put($"hold/{tool}", metal ?? Sheet.ColourOf(grade));
        if (guise.Flesh == Flesh.Ghost && !isOne) Fade(ink);
        return ink;

        void Put(string name, Color dye = default, Layer? under = null)
        {
            var layer = this[$"{figure}/{name}"];
            for (var n = 0; n < layer.At.Length; n++)
            {
                var (at, dot) = (layer.At[n], layer.Ink[n]);
                if (isOne && at >= Tall * SheetWide) break;
                if (isOne && at % SheetWide >= Wide) continue;
                // Nobody has mended anything for whoever has been in the ground.
                if (isRagged && name[0] is 't' or 'l' && Noise.Unit(0x3A9, at % SheetWide % Wide / 3, at / SheetWide % Tall / 2) < 0.2f) continue;
                // Hair doesn't stick out of the top of a hat.
                if (under is not null && under.Low.Value[at / SheetWide / Tall * SheetWide + at % SheetWide] > at / SheetWide % Tall) continue;
                ink[isOne ? at / SheetWide * Wide + at % SheetWide : at] = dot.A != Dyed ? dot : new Color(dye.R * dot.R / 255, dye.G * dot.R / 255, dye.B * dot.R / 255);
            }
        }
    }

    /// <summary>What there is to see of somebody who isn't there any more: all of one pale colour, and less of it the further down.</summary>
    private static void Fade(Color[] ink)
    {
        for (var at = 0; at < ink.Length; at++)
        {
            if (ink[at].A == 0) continue;
            var (light, down) = ((ink[at].R * 0.3f + ink[at].G * 0.59f + ink[at].B * 0.11f) / 255, at / SheetWide % Tall);
            var isLying = at / SheetWide / Tall == Down - 1;
            ink[at] = Color.Lerp(new Color(24, 62, 92), new Color(214, 246, 255), light) * (isLying ? 0.6f : Math.Clamp((74 - down) / 40f, 0.16f, 0.92f));
        }
    }

    /// <summary>The better it is the more there is to it.</summary>
    private static string HelmOf(Grade grade) => grade < Grade.Copper ? "helm/0" : grade < Grade.Gold ? "helm/1" : "helm/2";

    private static string? NameOf(Gear gear) => gear switch { Gear.Sword => "sword", Gear.Spear => "spear", Gear.Axe => "axe", Gear.Pick => "pick", Gear.Shovel => "shovel", _ => null };

    private static Color[] Colours(string hex) => [.. hex.Split(' ').Select(h => Convert.ToInt32(h, 16)).Select(v => new Color(v >> 16, v >> 8 & 255, v & 255))];
}

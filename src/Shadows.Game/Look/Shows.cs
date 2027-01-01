namespace Shadows.Game.Look;

/// <summary>Everything that can be on the screen over the world itself. Each can be had there or not. Kept by name: a new one can go anywhere.</summary>
internal enum Shown : byte
{
    /// <summary>How they are, how much they have learned and how much they carry. While they are hurt it is shown whatever this says.</summary>
    Health,
    Belt,
    /// <summary>Which key reaches each place on the belt, and each of its rows.</summary>
    BeltKeys,
    /// <summary>What the thing in hand is called.</summary>
    Held,
    /// <summary>The one line that says what just happened.</summary>
    Messages,
    /// <summary>What other people say.</summary>
    Talk,
    Names,
    /// <summary>A key over whatever it would do something with.</summary>
    Keys,
    /// <summary>A small picture of what they have in mind, while they are choosing it and walking it through shadow.</summary>
    Mind,
    /// <summary>How much there is left of the heart of the darkness, while they fight it.</summary>
    Heart,
    /// <summary>Where they are, and whose land that is.</summary>
    Place,
    Jobs,
    /// <summary>Points to spend, and people who are waiting for an answer.</summary>
    Reminders,
    Speed,
}

/// <summary>Which of those somebody has on their screen.</summary>
internal readonly record struct Shows
{
    private readonly uint _bits;

    private Shows(uint bits) => _bits = bits;

    /// <summary>As little as anyone can do with who hasn't said otherwise.</summary>
    public static readonly Shows Usual = Of([Shown.Health, Shown.Belt, Shown.Messages, Shown.Talk, Shown.Names, Shown.Keys, Shown.Mind, Shown.Heart]);

    public static readonly IReadOnlyList<Shown> All = Enum.GetValues<Shown>();

    public bool this[Shown what] => (_bits >> (int)what & 1) != 0;

    public Shows Turn(Shown what) => new(_bits ^ 1u << (int)what);

    public override string ToString()
    {
        var bits = _bits;
        return string.Join(' ', All.Where(what => (bits >> (int)what & 1) != 0));
    }

    /// <summary>What each is called where it can be chosen.</summary>
    public static string NameOf(Shown what) => what switch
    {
        Shown.Health => "Health, experience and load",
        Shown.Belt => "Belt",
        Shown.BeltKeys => "Belt keys",
        Shown.Held => "What is in your hand",
        Shown.Messages => "What just happened",
        Shown.Talk => "Talk",
        Shown.Names => "Names",
        Shown.Keys => "Keys to press",
        Shown.Mind => "What you have in mind",
        Shown.Heart => "The heart, in a fight",
        Shown.Place => "Where you are",
        Shown.Jobs => "Jobs",
        Shown.Reminders => "Reminders",
        _ => "Speed",
    };

    /// <summary>Takes a file's word for it, or whatever of that means anything.</summary>
    public static Shows Read(string? words) =>
        words is null ? Usual : Of(words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => Enum.TryParse<Shown>(w, out var what) && Enum.IsDefined(what) ? what : (Shown?)null).OfType<Shown>());

    private static Shows Of(IEnumerable<Shown> these) => new(these.Aggregate(0u, (bits, what) => bits | 1u << (int)what));
}

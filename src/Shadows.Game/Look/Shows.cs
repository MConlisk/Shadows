namespace Shadows.Game.Look;

/// <summary>Everything that can be on the screen over the world itself. Each can be had there or not. Kept by name: a new one can go anywhere.</summary>
internal enum Shown : byte
{
    /// <summary>How they are, even while there is nothing wrong with them. When there is, it is shown whatever this says.</summary>
    Health,
    /// <summary>How much they carry of all they can.</summary>
    Load,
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
    /// <summary>A small picture of what they have in mind, while they are choosing it or holding on to it.</summary>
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
    public static readonly Shows Usual = Of([Shown.Belt, Shown.Messages, Shown.Talk, Shown.Names, Shown.Keys, Shown.Mind, Shown.Heart]);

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
        Shown.Health => "Health, even while you are well",
        Shown.Load => "How much you carry",
        Shown.Belt => "Your belt",
        Shown.BeltKeys => "The keys that reach your belt",
        Shown.Held => "What is in your hand, by name",
        Shown.Messages => "What just happened, in a line",
        Shown.Talk => "What other people say",
        Shown.Names => "Names over people",
        Shown.Keys => "Keys, over what you could use them on",
        Shown.Mind => "A small picture of what you have in mind",
        Shown.Heart => "The health of the darkness, in a fight",
        Shown.Place => "Where you are, and whose land it is",
        Shown.Jobs => "Your jobs, and how far along they are",
        Shown.Reminders => "Points to spend, and who is waiting for you",
        _ => "How fast the game is running",
    };

    /// <summary>Takes a file's word for it, or whatever of that means anything.</summary>
    public static Shows Read(string? words) =>
        words is null ? Usual : Of(words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => Enum.TryParse<Shown>(w, out var what) && Enum.IsDefined(what) ? what : (Shown?)null).OfType<Shown>());

    private static Shows Of(IEnumerable<Shown> these) => new(these.Aggregate(0u, (bits, what) => bits | 1u << (int)what));
}

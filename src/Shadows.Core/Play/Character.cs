namespace Shadows.Core.Play;

/// <summary>What someone can be good at. Stored as a byte: add new ones at the end.</summary>
public enum AttributeKind : byte
{
    /// <summary>How much they can carry, and which swords they can swing.</summary>
    Strength,
    /// <summary>How quickly they strike, and which spears and boots they can use.</summary>
    Agility,
    /// <summary>How much hurt they can take, and which helms and mail they can wear.</summary>
    Toughness,
    /// <summary>What they can make, and which tools they can use.</summary>
    Skill,
}

/// <summary>What someone is by trade. Each has one craft whose best only they can make. Stored as a byte: add new ones at the end.</summary>
public enum CharacterClass : byte
{
    /// <summary>They haven't said yet.</summary>
    None,
    Fighter,
    Warden,
    Smith,
    Builder,
}

/// <summary>All there is to keep or send about a character: what they are, what they have learnt, the points they put into each attribute, and how they look.</summary>
public readonly record struct CharacterState(CharacterClass Class, int Experience, int Strength = 0, int Agility = 0, int Toughness = 0, int Skill = 0, Looks Looks = default)
{
    public int this[AttributeKind kind] => kind switch
    {
        AttributeKind.Strength => Strength,
        AttributeKind.Agility => Agility,
        AttributeKind.Toughness => Toughness,
        AttributeKind.Skill => Skill,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    internal CharacterState With(AttributeKind kind, int points) => kind switch
    {
        AttributeKind.Strength => this with { Strength = points },
        AttributeKind.Agility => this with { Agility = points },
        AttributeKind.Toughness => this with { Toughness = points },
        AttributeKind.Skill => this with { Skill = points },
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    internal int Spent => Strength + Agility + Toughness + Skill;
}

/// <summary>
/// Who someone is, as far as the rules care. Hunting and jobs teach them, each level is worth some points, and points in
/// an attribute decide what they can carry, use and make. There are never enough points for all four.
/// </summary>
public sealed class Character
{
    /// <summary>What everybody has in each attribute to begin with, and the most anybody can have.</summary>
    public const int AtFirst = 3, MostOfOne = 15;
    public const int TopLevel = 15, PointsEach = 2;
    /// <summary>The health of anyone no tougher than they began.</summary>
    public const double UsualHealth = 100;

    public static readonly IReadOnlyList<AttributeKind> Attributes = Enum.GetValues<AttributeKind>();

    /// <summary>Those there are to choose from.</summary>
    public static readonly IReadOnlyList<CharacterClass> Classes = [.. Enum.GetValues<CharacterClass>().Where(c => c != CharacterClass.None)];

    /// <summary>Someone who has just said what they are, and learnt nothing yet.</summary>
    public static Character Beginning(CharacterClass who) => new() { State = new(who, 0) };

    public CharacterState State { get; private set; }

    /// <summary>Goes up whenever anything here does, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    public CharacterClass Class => State.Class;
    public int Experience => State.Experience;
    /// <summary>Makes no difference to what they can do.</summary>
    public Looks Looks => State.Looks;
    public int Level => LevelAt(State.Experience);
    public int this[AttributeKind kind] => AtFirst + Bonus(State.Class, kind) + State[kind];

    /// <summary>Points earned and not yet put into anything.</summary>
    public int Unspent => PointsEach * (Level - 1) - State.Spent;

    /// <summary>How much weight they can carry. The same in every world.</summary>
    public int Carries => 300 + 100 * this[AttributeKind.Strength];

    public double FullHealth => UsualHealth + 5 * (this[AttributeKind.Toughness] - AtFirst);

    /// <summary>How long a swing takes them, next to someone no more agile than they began.</summary>
    public double SwingTime => 1 - 0.02 * (this[AttributeKind.Agility] - AtFirst);

    /// <summary>All the experience it takes to reach a level.</summary>
    public static int ExperienceFor(int level) => 20 * level * (level - 1);

    /// <summary>The head start a class has in an attribute.</summary>
    public static int Bonus(CharacterClass who, AttributeKind kind) => (who, kind) switch
    {
        (CharacterClass.Fighter, AttributeKind.Strength) or (CharacterClass.Warden, AttributeKind.Toughness)
            or (CharacterClass.Smith, AttributeKind.Skill) or (CharacterClass.Builder, AttributeKind.Agility) => 3,
        (CharacterClass.Fighter, AttributeKind.Toughness) or (CharacterClass.Warden or CharacterClass.Smith, AttributeKind.Strength)
            or (CharacterClass.Builder, AttributeKind.Skill) => 1,
        _ => 0,
    };

    /// <summary>Only a builder can put up whatever makes a building work.</summary>
    public bool IsBuilder => Class == CharacterClass.Builder;

    public bool CanUse(Item item) => (item != Item.Cutter || IsBuilder) && (Grades.ToUse(item) is not var (kind, least) || this[kind] >= least);

    public bool IsMasterOf(Recipe recipe) => recipe.Master == CharacterClass.None || recipe.Master == Class;

    public bool CanMake(Recipe recipe) => IsMasterOf(recipe) && this[AttributeKind.Skill] >= recipe.Skill;

    /// <summary>Points wait until they have said what they are, or a class's head start could take an attribute past the most it can be.</summary>
    public bool CanRaise(AttributeKind kind) => Class != CharacterClass.None && Unspent > 0 && Enum.IsDefined(kind) && this[kind] < MostOfOne;

    /// <summary>What they are is chosen once.</summary>
    internal bool TryChoose(CharacterClass who)
    {
        if (Class != CharacterClass.None || !Classes.Contains(who)) return false;
        (State, Changes) = (State with { Class = who }, Changes + 1);
        return true;
    }

    /// <summary>Unlike what they are, how they look can be changed whenever they like.</summary>
    internal void Dress(Looks looks)
    {
        if (looks != Looks) (State, Changes) = (State with { Looks = looks }, Changes + 1);
    }

    internal bool TryRaise(AttributeKind kind)
    {
        if (!CanRaise(kind)) return false;
        (State, Changes) = (State.With(kind, State[kind] + 1), Changes + 1);
        return true;
    }

    /// <summary>Returns whether it brought them to a new level. At the top there is nothing more to learn.</summary>
    internal bool Learn(int experience)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(experience);
        var (before, most) = (Level, ExperienceFor(TopLevel));
        (State, Changes) = (State with { Experience = experience > most - Experience ? most : Experience + experience }, Changes + 1);
        return Level > before;
    }

    /// <summary>Puts back what a save or a host says. False if nobody could be that.</summary>
    internal bool TryRestore(CharacterState state)
    {
        if (!Enum.IsDefined(state.Class) || state.Experience < 0 || state.Experience > ExperienceFor(TopLevel)) return false;
        // Each is checked before they are added up, so the sum can't overflow.
        if (Attributes.Any(kind => state[kind] < 0 || state[kind] > MostOfOne - AtFirst - Bonus(state.Class, kind))) return false;
        if (state.Spent > (state.Class == CharacterClass.None ? 0 : PointsEach * (LevelAt(state.Experience) - 1))) return false;
        (State, Changes) = (state, Changes + 1);
        return true;
    }

    private static int LevelAt(int experience)
    {
        var level = 1;
        while (level < TopLevel && experience >= ExperienceFor(level + 1)) level++;
        return level;
    }
}

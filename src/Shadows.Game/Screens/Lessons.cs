using Shadows.Core.Play;
using Shadows.Game.Look;

namespace Shadows.Game.Screens;

/// <summary>
/// What somebody new has still to find out, as keys to press and a word for each. Whatever they have done is known, and goes.
/// </summary>
internal sealed class Lessons
{
    private enum Lesson { Walk, Jump, Dig, Menu }

    private static readonly IReadOnlyList<(Lesson What, string Keys, string Does)> All =
        [(Lesson.Walk, "A D", "walk"), (Lesson.Jump, "Space", "jump"), (Lesson.Dig, Pen.LeftButton, "dig"), (Lesson.Menu, "Esc", "menu")];

    private readonly HashSet<Lesson> _known = [];

    public IReadOnlyList<(string Keys, string Does)> Left { get; private set; } = [.. All.Select(l => (l.Keys, l.Does))];

    public void Learn(in Intent did, bool isInMenu)
    {
        var before = _known.Count;
        if (did.Walk != 0) _known.Add(Lesson.Walk);
        if (did.Jump) _known.Add(Lesson.Jump);
        if (did.Dig is not null) _known.Add(Lesson.Dig);
        if (isInMenu) _known.Add(Lesson.Menu);
        if (_known.Count != before) Left = [.. All.Where(l => !_known.Contains(l.What)).Select(l => (l.Keys, l.Does))];
    }
}

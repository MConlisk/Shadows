using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Look;
using Shadows.Net;

namespace Shadows.Game.Screens;

/// <summary>Where the game opens: who you are, and whose world to walk in. Behind it, someone is already walking.</summary>
internal sealed class TitleScreen : IScreen
{
    private const int RowTall = 27, Wide = 260;

    /// <summary>One line of a page: something to press, or something to fill in.</summary>
    private sealed record Row(string Label, Func<IScreen?>? Press = null, Field? Field = null, string About = "");

    private sealed class Field(string text, int most, bool secret = false)
    {
        public string Text { get; set; } = text;
        public int Most => most;
        public string Shown => secret ? new string('*', Text.Length) : Text;
    }

    private readonly Shell _shell;
    private readonly Field _name, _address, _password = new("", 60, secret: true), _port = new($"{Door.UsualPort}", 5), _newPassword = new("", 60, secret: true);
    private readonly Realm _behind = new(Realm.NewSeed());
    private readonly Traveller _walker;
    private Stance? _before;
    private readonly Random _dice = new();
    private Row[] _page;
    private bool _isFront = true;
    private Mode _mode;
    private string? _message;
    private int _at;
    private double _time;
    private Dial _turning = Dial.Grass;

    public TitleScreen(Shell shell, string? message = null)
    {
        (_shell, _message) = (shell, message);
        (_name, _address) = (new Field(shell.Profile.Name, Realm.LongestName), new Field(shell.Profile.Address, 80));
        _behind.Join("walker", "walker", out var walker);
        _walker = walker!;
        _behind.Dress(_walker, shell.Profile.Looks ?? Looks.Of(shell.Profile.Name));
        _mode = shell.Profile.Mode;
        (_page, _at) = (Front(), Play);
    }

    public IScreen? Step()
    {
        _time += Journey.Tick;
        Wander();
        var input = _shell.Input;
        if (input.Tapped(Keys.Escape))
        {
            if (_isFront) return null;
            Return();
        }
        if (input.Tapped(Keys.Down) || input.Tapped(Keys.Tab)) _at = (_at + 1) % _page.Length;
        if (input.Tapped(Keys.Up)) _at = (_at + _page.Length - 1) % _page.Length;

        var under = Under();
        if (input.MouseMoved && under is { } row) _at = row;
        if (_page[_at].Field is { } field)
        {
            foreach (var letter in input.Typed)
                if (letter == '\b') field.Text = field.Text.Length == 0 ? "" : field.Text[..^1];
                else if (!char.IsControl(letter) && field.Text.Length < field.Most) field.Text += letter;
            if (input.Tapped(Keys.Enter)) _at++;
        }
        else if (input.Tapped(Keys.Enter) || (input.LeftClicked && under == _at)) return _page[_at].Press!();
        return this;
    }

    public void Draw(double dt, double share)
    {
        var stage = _shell.Stage;
        var (view, glass, pen) = (stage.View, stage.Glass, stage.Pen);
        var body = Stance.Of(_walker.Journey.Body);
        var you = (_before ?? body).To(body, share);
        view.Follow(you, dt);
        stage.Scene.Draw(stage.Frame, view, new Sights(_walker.Journey, _behind.Claims, _behind.Lands, [], null, null, [], null, false, _time, IsPicture: true, You: you));
        stage.Show();

        glass.Begin();
        var middle = glass.Size.X / 2;
        DrawName(pen, middle);
        var y = Top;
        for (var n = 0; n < _page.Length; n++, y += RowTall)
        {
            var (row, isAt) = (_page[n], n == _at);
            pen.Plate(new Rectangle(middle - Wide / 2, y, Wide, RowTall - 4), isAt ? "gold" : "brown", isAt ? new Color(176, 156, 140) : new Color(168, 160, 156));
            if (row.Field is not { } field)
            {
                pen.Centred(row.Label, middle, y + 4, isAt ? Color.White : Pen.Ink);
                continue;
            }
            pen.Text(row.Label, middle - Wide / 2 + 10, y + 4, isAt ? Color.White : Pen.Quiet);
            pen.Box(middle - 40, y + 3, Wide / 2 + 34, 17, Pen.Panel * 0.7f);
            var shown = field.Shown + (isAt && _time % 1 < 0.6 ? "_" : "");
            while (pen.Width(shown) > Wide / 2 + 28) shown = shown[1..];
            pen.Text(shown, middle - 36, y + 4, isAt ? Pen.Lit : Pen.Ink);
        }
        if (_page[_at].About is { Length: > 0 } about)
        {
            var wide = pen.Width(about) + 20;
            pen.Box(middle - wide / 2, y, wide, 22, Pen.Panel * 0.8f);
            pen.Centred(about, middle, y + 4, Pen.Ink);
        }
        if (_message is { } words)
        {
            var lines = pen.Wrap(words, glass.Size.X - 60).ToArray();
            pen.Box(0, glass.Size.Y - 20 - lines.Length * 16, glass.Size.X, lines.Length * 16 + 12, Pen.Panel * 0.85f);
            for (var n = 0; n < lines.Length; n++) pen.Centred(lines[n], middle, glass.Size.Y - 14 - (lines.Length - n) * 16, Pen.Lit);
        }
        pen.Batch.End();
    }

    /// <summary>The name of the game, and the shadows of it.</summary>
    private void DrawName(Pen pen, int middle)
    {
        const string name = "SHADOWS";
        const int size = Pen.Plain * 6, top = 24;
        for (var n = 5; n > 0; n--)
        {
            var drift = (float)Math.Sin(_time * 0.5 + n * 0.7) * n;
            pen.Print(name, middle + (int)(n * 5 + drift), top + n * 2, new Color(44, 18, 66) * (0.5f / n), size);
        }
        for (var n = 0; n < 4; n++) pen.Print(name, middle + (n % 2 * 2 - 1) * 2, top + (n / 2 * 2 - 1) * 2, new Color(24, 14, 32), size);
        pen.Print(name, middle, top, new Color(244, 232, 206), size);
    }

    public void Dispose() { }

    /// <summary>Where the front page's likeliest choice is.</summary>
    private const int Play = 0;
    private const int Top = 134;

    private int? Under()
    {
        var (at, wide) = (_shell.Stage.Glass.PixelAt(_shell.Input.Mouse), _shell.Stage.Glass.Size.X);
        var (x, y) = (at.X - wide / 2, at.Y - Top);
        return Math.Abs(x) < Wide / 2 && y >= 0 && y < _page.Length * RowTall ? y / RowTall : null;
    }

    private Row[] Front() =>
    [
        new("Play", () => Sit(() => Sitting.Here(Mine(), _shell.Profile))),
        new("Let others in", () => Turn(Hosting())),
        new("Join somebody", () => Turn(Joining())),
        new("Name", Field: _name),
        new(_mode.ToString(), () =>
        {
            _mode = _mode == Mode.Normal ? Mode.Hardcore : Mode.Normal;
            _page = Front();
            return this;
        }, About: Words.About(_mode).Split(": ", 2)[^1] is var about ? $"{char.ToUpperInvariant(about[0])}{about[1..]}" : ""),
        new("Quit", () => null),
    ];

    private Row[] Hosting() =>
    [
        new("Password", Field: _newPassword, About: "Without one, anybody who can reach you can come in."),
        new("Port", Field: _port),
        new("Open the door", () =>
        {
            if (!int.TryParse(_port.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535) return Stay("The port has to be a number from 1 to 65535.");
            return Sit(() => Sitting.Here(Mine(), _shell.Profile, port, _newPassword.Text));
        }),
        new("Back", Return),
    ];

    private Row[] Joining() =>
    [
        new("Address", Field: _address, About: "Such as 192.168.1.5, or play.example.com."),
        new("Password", Field: _password),
        new("Join", () => Door.TryParse(_address.Text, out var host, out var port) ? Sit(() => Sitting.There(host, port, _shell.Profile, _password.Text)) : Stay("That isn't an address.")),
        new("Back", Return),
    ];

    private RealmFile Mine() => new(_shell.Profile.WorldPath(_mode), () => new Realm(Realm.NewSeed(), mode: _mode));

    private IScreen Turn(Row[] page)
    {
        (_page, _message, _at, _isFront) = (page, null, 0, false);
        return this;
    }

    private IScreen Return()
    {
        (_page, _message, _at, _isFront) = (Front(), null, Play, true);
        return this;
    }

    private IScreen Stay(string why)
    {
        _message = why;
        return this;
    }

    private IScreen Sit(Func<Sitting> sit)
    {
        if (Realm.CleanName(_name.Text) is not { } name) return Stay("You need a name, with letters or numbers in it.");
        _shell.Profile.Remember(name, _address.Text.Trim(), _mode);
        return PlayScreen.Open(_shell, sit);
    }

    /// <summary>A walk that never ends, through one place after another.</summary>
    private void Wander()
    {
        var journey = _walker.Journey;
        _before = Stance.Of(journey.Body);
        if (_dice.Next(400) == 0) _turning = (Dial)_dice.Next(DimensionId.Dials);
        _behind.Act(_walker, new Intent { Walk = 0.55f, Turning = _turning, Jump = _time > 1 && (journey.Body.SpeedX == 0 || journey.Body.SpeedY < 0) });
    }
}

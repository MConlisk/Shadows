using System.Globalization;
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
    private const int RowTall = 20, Wide = 300;

    /// <summary>One line of a page: something to press, or something to fill in.</summary>
    private sealed record Row(string Label, Func<IScreen?>? Press = null, Field? Field = null);

    private sealed class Field(string text, int most, bool secret = false)
    {
        public string Text { get; set; } = text;
        public int Most => most;
        public string Shown => secret ? new string('*', Text.Length) : Text;
    }

    private readonly Shell _shell;
    private readonly Field _name, _address, _password = new("", 60, secret: true), _port = new($"{Door.UsualPort}", 5), _newPassword = new("", 60, secret: true);
    private readonly Realm _behind = new(random: new Random(1));
    private readonly Traveller _walker;
    private readonly Random _dice = new();
    private Row[] _page;
    private string _about = "";
    private bool _isFront = true;
    private Mode _mode;
    private string? _message;
    private int _at;
    private double _time;
    private Turning _turning = new(Dial.Grass, 1);

    public TitleScreen(Shell shell, string? message = null)
    {
        (_shell, _message) = (shell, message);
        (_name, _address) = (new Field(shell.Profile.Name, Realm.LongestName), new Field(shell.Profile.Address, 80));
        _behind.Join("walker", "walker", false, out var walker);
        _walker = walker!;
        _behind.Dress(_walker, shell.Profile.Looks ?? Looks.Of(shell.Profile.Name));
        _mode = shell.Profile.Mode;
        (_page, _about, _at) = (Front(), Words.About(_mode), Play);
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

    public void Draw(double dt)
    {
        var stage = _shell.Stage;
        var (view, pen) = (stage.View, stage.Pen);
        view.Follow(_walker.Journey.Body, dt);
        stage.Scene.Draw(stage.Frame, view, new Sights(_walker.Journey, _behind.Claims, _behind.Lands, [], null, null, [], null, false, _time, IsPicture: true));

        pen.Batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        var middle = view.Size.X / 2;
        pen.Box(0, 0, view.Size.X, view.Size.Y, Pen.Panel * 0.35f);
        pen.Centred("SHADOWS", middle, 34, Pen.Ink, Pen.Plain * 4);
        var y = Top;
        var about = _about.Length == 0 ? [] : pen.Wrap(_about, 420).ToArray();
        pen.Box(middle - 230, y - 14, 460, _page.Length * RowTall + 24 + about.Length * 15, Pen.Panel * 0.78f);
        for (var n = 0; n < _page.Length; n++, y += RowTall)
        {
            var (row, ink) = (_page[n], n == _at ? Pen.Lit : Pen.Ink);
            if (row.Field is not { } field)
            {
                pen.Centred(row.Label, middle, y, ink);
                continue;
            }
            pen.Text(row.Label, middle - Wide / 2, y, n == _at ? Pen.Lit : Pen.Quiet);
            pen.Box(middle - 40, y - 1, Wide / 2 + 40, 17, new Microsoft.Xna.Framework.Color(30, 30, 46));
            var shown = field.Shown + (n == _at && _time % 1 < 0.6 ? "_" : "");
            while (pen.Width(shown) > Wide / 2 + 32) shown = shown[1..];
            pen.Text(shown, middle - 36, y, ink);
        }
        for (var n = 0; n < about.Length; n++) pen.Centred(about[n], middle, y + 4 + n * 15, Pen.Quiet);
        if (_message is { } words)
        {
            var lines = pen.Wrap(words, view.Size.X - 60).ToArray();
            pen.Box(0, view.Size.Y - 20 - lines.Length * 16, view.Size.X, lines.Length * 16 + 12, Pen.Panel * 0.85f);
            for (var n = 0; n < lines.Length; n++) pen.Centred(lines[n], middle, view.Size.Y - 14 - (lines.Length - n) * 16, Pen.Lit);
        }
        pen.Batch.End();
    }

    public void Dispose() { }

    /// <summary>Where the front page's likeliest choice is.</summary>
    private const int Play = 2;
    private const int Top = 132;

    private int? Under()
    {
        var view = _shell.Stage.View;
        var (x, y) = ((_shell.Input.Mouse.X - view.Inset.X) / view.Scale - view.Size.X / 2, (_shell.Input.Mouse.Y - view.Inset.Y) / view.Scale - Top + 2);
        return Math.Abs(x) < Wide / 2 && y >= 0 && y < _page.Length * RowTall ? y / RowTall : null;
    }

    private Row[] Front() =>
    [
        new("Your name", Field: _name),
        new($"Your world: {_mode.ToString().ToLowerInvariant()}", () =>
        {
            _mode = _mode == Mode.Normal ? Mode.Hardcore : Mode.Normal;
            (_page, _about) = (Front(), Words.About(_mode));
            return this;
        }),
        new("Play alone", () => Sit(() => Sitting.Here(Mine(), _shell.Profile))),
        new("Play, and let others join you", () => Turn(Hosting(), "Your world runs on this computer while you play. Leave the password empty to let in anyone who can reach you.")),
        new("Join someone", () => Turn(Joining(), "Ask whoever is hosting for the address. It looks like 192.168.1.5, or a name like play.example.com.")),
        new("Quit", () => null),
    ];

    private Row[] Hosting() =>
    [
        new("Password", Field: _newPassword),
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
        new("Address", Field: _address),
        new("Password", Field: _password),
        new("Join", () => Door.TryParse(_address.Text, out var host, out var port) ? Sit(() => Sitting.There(host, port, _shell.Profile, _password.Text)) : Stay("That isn't an address.")),
        new("Back", Return),
    ];

    private RealmFile Mine() => new(_shell.Profile.WorldPath(_mode), () => new Realm(mode: _mode));

    private IScreen Turn(Row[] page, string about)
    {
        (_page, _about, _message, _at, _isFront) = (page, about, null, 0, false);
        return this;
    }

    private IScreen Return()
    {
        (_page, _about, _message, _at, _isFront) = (Front(), Words.About(_mode), null, Play, true);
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

    /// <summary>A walk that never ends, turning one dial and then another.</summary>
    private void Wander()
    {
        var journey = _walker.Journey;
        if (_dice.Next(400) == 0) _turning = new Turning((Dial)_dice.Next(DimensionId.Dials), _dice.Next(2) * 2 - 1);
        _behind.Act(_walker, new Intent { Walk = 0.55f, Turning = _turning, Jump = _time > 1 && (journey.Body.SpeedX == 0 || journey.Body.SpeedY < 0) });
    }
}

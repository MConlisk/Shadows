using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>One player walking the dimensions: where they are, what they see, what they carry and what they do.</summary>
public sealed class Journey
{
    /// <summary>How far away someone can dig or build, in squares.</summary>
    public const double ArmsLength = 6;
    /// <summary>The longest step worth simulating at once. Longer, and a fall could pass through a floor.</summary>
    public const double LongestStep = 1 / 45.0;

    /// <summary>The length of every step when more than one computer is involved, so each works out the same journey.</summary>
    public const double Tick = 1 / 60.0;

    /// <summary>How far away a bench can be used, in squares to either side and up or down.</summary>
    public const int BenchReach = 5;
    /// <summary>How far from a lamp there is light enough to keep corruption off, in squares.</summary>
    public const int LampReach = 7;
    /// <summary>How far off a claim stone can be for what is on its land to be mended there, in squares to either side and up or down.</summary>
    private const int MendsAcross = 6, MendsUp = Building.Skirt;
    private const double LieStill = 3.5, Unhurt = 0.34, UnhurtByBeasts = 0.7, BeforeHealing = 6, HealingRate = 5;
    /// <summary>Health a second that lava takes from whoever is in it. Armor is no help against fire.</summary>
    public const double Scald = 12;

    private readonly Lands _lands;
    private readonly ClaimBook _claims;
    private readonly ChestBook _chests;
    private readonly Func<int, int, Tile> _passable;
    private readonly List<(Item Item, int Count)> _spilled = [];
    private double _dug, _sinceHurt = BeforeHealing, _sinceSwing = 1, _swingTime = 1;

    /// <param name="chests">What is in every chest. A guest has none of it: they are told what is in the one they open.</param>
    /// <param name="feet">The row to stand on, if it is not the ground there: for scenes under the bottom fold.</param>
    public Journey(string name, Lands lands, ClaimBook claims, DimensionId start, int x, ChestBook? chests = null, int? feet = null)
        : this(name, lands, claims, start, x + 0.5, (double?)feet ?? StandingAt(lands, start, x), new Pack(), chests: chests) { }

    internal Journey(string name, Lands lands, ClaimBook claims, DimensionId start, double x, double feet, Pack pack, double? health = null, ChestBook? chests = null, Character? character = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, _lands, _claims, _chests, Pack, Character) = (name, lands, claims, chests ?? new ChestBook(), pack, character ?? new Character());
        (Body, Health) = (new Body(x, feet), health ?? Character.FullHealth);
        Curtain = new Curtain(start, Body.Column, claims, lands.GroundAt);
        Deck = new Deck(lands.Town);
        _passable = PassableAt;
        Body.LiftClear(_passable);
    }

    public string Name { get; }
    public Body Body { get; }
    public Curtain Curtain { get; }
    public Pack Pack { get; }
    public Character Character { get; }
    public Deck Deck { get; }

    /// <summary>The card they are holding up, if they are.</summary>
    public Card? CardInHand { get; private set; }

    /// <summary>The dimension underfoot. In mid-shadow this is not yet <see cref="Curtain.Heading"/>.</summary>
    public DimensionId Here => Curtain.At(Body.Column);

    public double Health { get; private set; }

    /// <summary>Seconds left lying where you fell, before you wake somewhere safe.</summary>
    public double Fallen { get; private set; }

    /// <summary>How far through a swing you are, 0 to 1. At rest it is 1.</summary>
    public double Swing => Math.Min(1, _sinceSwing / _swingTime);

    /// <summary>What is in hand, if they really have it.</summary>
    public Item Held { get; private set; }

    /// <summary>Where a swing that began this step was aimed.</summary>
    public Spot? Swung { get; private set; }

    /// <summary>What came of trying to set down the claim stone this step, if you did.</summary>
    public ClaimOutcome? Claimed { get; private set; }

    /// <summary>The claim whose stone was dug out this step, if one was, and how many columns are wild again for it.</summary>
    internal (Claim Claim, int Lost)? Unclaimed { get; private set; }

    /// <summary>The chest they have open.</summary>
    public Chest? Opened { get; private set; }

    /// <summary>Things came out of a chest dug up this step: whether half of it still stands, and whose land it was on.</summary>
    internal (bool HalfIsLeft, Stronghold? On)? Emptied { get; private set; }

    /// <summary>Who or what hurt them last.</summary>
    internal Foe Foe { get; private set; } = new();

    /// <summary>The square dug out this step was only an echo, so there was nothing in it to keep.</summary>
    public bool DugEcho { get; private set; }

    /// <summary>What there is in a square to be dug: whatever is in front.</summary>
    private enum Layer { Tile, Part, Wall, Wire }

    /// <summary>The square being dug and how far along it is, 0 to 1.</summary>
    public (Spot Spot, double Share)? Digging { get; private set; }

    public Column ColumnAt(int x) => _lands.At(Curtain.At(x), x);

    public Tile TileAt(int x, int row) => ColumnAt(x)[row];

    public Fitting FittingAt(Spot spot) => ColumnAt(spot.X).FittingAt(spot.Row);

    /// <summary>A lamp with a wire behind it shines when the wire says so, if there is power for it. Any other always does.</summary>
    public bool IsLit(Spot lamp) => ColumnAt(lamp.X) is var column && (!column.FittingAt(lamp.Row).HasWire || column.IsCarried(lamp.Row) || _lands.LayoutOf(column.Dimension).IsLit(lamp));

    /// <summary>What is being made on the wires that a square has to do with, and what the lamps on them would take. Null if no generator is wired to it.</summary>
    public (int Made, int Asked)? PowerAt(Spot at) => _lands.LayoutOf(Curtain.At(at.X)) is var layout && layout.MainsAt(at) is { } mains ? layout.PowerOf(mains) : null;

    /// <summary>Why a generator or a grinder doesn't run where it is, or wouldn't if it were put there.</summary>
    public Idle WhyIdle(Spot at, Part part) => Engines.WhyIdle(_lands, Curtain.At(at.X), at, part);

    /// <summary>They have a wire cutter in hand, so what they see and touch is wire.</summary>
    public bool IsWiring => Held == Item.Cutter;

    public void Step(Intent want, double dt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dt);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dt, LongestStep);
        (Claimed, DugEcho, Unclaimed, Emptied) = (null, false, null, null);
        want = WithHands(want);
        Move(want, dt);
        if (Fallen > 0)
        {
            (Digging, Opened) = (null, null);
            if ((Fallen -= dt) <= 0) Wake();
            return;
        }
        if ((_sinceHurt += dt) > BeforeHealing) Health = Math.Min(Character.FullHealth, Health + HealingRate * dt);
        InLava(dt);
        Dig(want.Dig, dt);
        if (want.Place is { } spot) TryPlace(spot, want.Holding, isApart: want.Down);
        if (Opened is { } chest && !IsStillOpen(chest)) Opened = null;
    }

    /// <summary>
    /// The part of a step that a player's own computer can work out before the server has said so: where they go, and
    /// how far along their digging is. What comes of the digging is for the server to say.
    /// </summary>
    internal void Foresee(Intent want, double dt)
    {
        want = WithHands(want);
        Move(want, dt);
        if (Fallen > 0 || want.Dig is not { } spot || !CanDig(spot))
        {
            (_dug, Digging) = (0, null);
            return;
        }
        if (Digging?.Spot != spot) _dug = 0;
        Digging = (spot, Math.Min(1, (_dug += dt) / DigTime(spot)));
    }

    /// <summary>Takes a step again after being put right: only the walking, since nothing else was in doubt.</summary>
    internal void Retrace(Intent want, double dt)
    {
        if (Fallen > 0) want = new Intent();
        Body.Step(_passable, Machinery.BoxesNear(_lands, Here, Body.X), want.Walk, want.Run, want.Jump, dt, want.Down);
        Curtain.Follow(Body.Column, want.Turning, Deck[want.Card]?.Dimension);
    }

    /// <summary>Them as whatever they are standing on sees them.</summary>
    internal Passenger AsPassenger => new(Body, Here, _passable);

    /// <summary>Takes the server's word for where they are.</summary>
    internal void Correct(BodyState body, CurtainState curtain) => (Body.State, Curtain.State) = (body, curtain);

    internal void Correct(double health, double fallen) => (Health, Fallen) = (health, fallen);

    /// <summary>And for what is in the chest they have open.</summary>
    internal void Correct(Chest? opened) => Opened = opened;

    private void Move(Intent want, double dt)
    {
        if (Fallen > 0) want = new Intent();
        Swung = null;
        Held = Has(want.Holding) > 0 && Character.CanUse(want.Holding) ? want.Holding : default;
        if ((_sinceSwing += dt) >= _swingTime && want.Strike is { } at) (Swung, _sinceSwing, _swingTime) = (at, 0, Weapon.Of(Held).Time * Character.SwingTime);
        Body.Step(_passable, Machinery.BoxesNear(_lands, Here, Body.X), want.Walk, want.Run, want.Jump, dt, want.Down);
        CardInHand = Deck[want.Card];
        Curtain.Follow(Body.Column, want.Turning, CardInHand?.Dimension);
    }

    /// <summary>Lava burns whoever is in it. Nobody heals while it does, and armor is no help.</summary>
    private void InLava(double dt)
    {
        if (TileAt(Body.Column, (int)Math.Floor(Body.Waist)) != Tile.Lava && TileAt(Body.Column, (int)Math.Floor(Body.Feet - 0.1)) != Tile.Lava) return;
        (Health, _sinceHurt) = (Math.Max(0, Health - Scald * dt), 0);
        if (Health <= 0) Fallen = LieStill;
    }

    /// <summary>What corrupted land does to whoever is on it. It has none of the force of a blow, but nobody heals while it goes on, and armor is no help.</summary>
    internal void Wither(double by)
    {
        if (Fallen > 0) return;
        (Health, _sinceHurt) = (Math.Max(0, Health - by), Math.Min(_sinceHurt, BeforeHealing - 2));
        if (Health <= 0) (Foe, Fallen) = (new(), LieStill);
    }

    /// <summary>The darkness has had the town, and nobody lives through that.</summary>
    internal void Perish()
    {
        if (Fallen <= 0) (Health, _sinceHurt, Foe, Fallen) = (0, 0, new(), LieStill);
    }

    /// <summary>Takes a blow. Returns whether it landed: someone just hurt has a moment to get clear, and longer from beasts, which come in packs.</summary>
    internal bool Hurt(double by, int way, Foe from)
    {
        if (Fallen > 0 || _sinceHurt < (from.IsRelentless ? UnhurtByBeasts : Unhurt)) return false;
        Foe = from;
        (Health, _sinceHurt) = (Math.Max(0, Health - by * 100 / (100 + Tools.Armor(Pack, Character))), 0);
        Body.Knock(way * 13, -11);
        if (Health <= 0) Fallen = LieStill;
        return true;
    }

    /// <summary>Whoever falls wakes beside their claim stone, or one of their team's, or in the town if there is none.</summary>
    internal (DimensionId Id, int X, int Row) WakesAt =>
        _claims.HomeOf(Name) is { } home ? (home.Dimension, home.X, home.Row) : (Town.Dimension, _lands.Town.Middle, _lands.Town.Level);

    private void Wake()
    {
        (Health, Fallen, _sinceHurt) = (Character.FullHealth, 0, BeforeHealing);
        GoHome();
    }

    /// <summary>Beside their claim stone, or in the town if it isn't standing anywhere.</summary>
    internal void GoHome() => Arrive(WakesAt.Id, WakesAt.X, WakesAt.Row);

    /// <summary>
    /// Out past the nearer border of someone else's land. Where nobody can dig, this is what keeps a visitor from being
    /// walled in for good.
    /// </summary>
    internal bool TryLeaveLand()
    {
        if (Fallen > 0 || Ground is not { IsCommon: false } land || IsTheirs(land)) return false;
        ArriveOutside(land, Body.Column);
        return true;
    }

    /// <summary>Puts them down past the nearer border of land they are kept out of.</summary>
    private void ArriveOutside(Stronghold land, int x)
    {
        var (id, way) = (land.Dimension, Land.Around(x - land.First) < land.Wide / 2 ? -1 : 1);
        for (var past = 0; past < Land.Width; past++, x += way)
        {
            if (_claims.At(id, x) is { IsCommon: false } held && !IsTheirs(held)) continue;
            Arrive(id, Land.Around(x), StandingAt(_lands, id, x));
            return;
        }
        // It is claimed all the way round, so there is nowhere left in it to be put down.
        GoHome();
    }

    /// <summary>Makes a card of where they stand. False if they have as many as anyone can.</summary>
    internal bool TrySnap() => Fallen <= 0 && Deck.TryAdd(new Card(Here, Land.Around(Body.Column), Math.Clamp((int)Math.Ceiling(Body.Feet - 0.01), 1, Column.Height)));

    /// <summary>Makes a card of where their stone stands, unless they have one of that dimension or no room for it.</summary>
    internal bool TryKeepHome() => _claims.Of(Name) is { } home && !Deck.All.Any(c => c.Dimension == home.Dimension) && Deck.TryAdd(new Card(home.Dimension, home.X, home.Row));

    /// <summary>What someone wants, as far as their hands are free for it. One that holds up a card does nothing else.</summary>
    private Intent WithHands(Intent want) =>
        want.Card is null ? want : Deck[want.Card] is null ? want with { Card = null } : want with { Turning = null, Dig = null, Place = null, Strike = null, Holding = default };

    private void Arrive(DimensionId id, int x, double feet)
    {
        Curtain.Jump(id, x);
        Body.State = new BodyState(x + 0.5, feet, 0, 0, false, 1);
        Body.LiftClear(_passable);
    }

    /// <summary>How many of something you have. The claim stone is in your hands whenever it isn't standing somewhere.</summary>
    public int Has(Item item) => item == Tile.ClaimStone ? _claims.Of(Name) is null ? 1 : 0 : Pack[item];

    /// <summary>The best of one kind of gear they carry and are able to use. It is used without asking.</summary>
    public Grade? Best(Gear gear) => Pack.Best(gear, Character);

    /// <summary>How many more of something they could carry.</summary>
    public int RoomFor(Item item) => (int)Math.Clamp((Character.Carries - Pack.Weight) / item.Weight, 0, int.MaxValue);

    /// <summary>Takes something up, or as many as can be carried. The rest is spilled, to be laid at their feet.</summary>
    internal void Gain(Item item, int count = 1)
    {
        var held = Math.Min(count, RoomFor(item));
        if (held > 0) Pack.Add(item, held);
        if (held < count) _spilled.Add((item, count - held));
    }

    /// <summary>What they have had to let go of since this was last asked.</summary>
    internal IReadOnlyList<(Item Item, int Count)> TakeSpilled()
    {
        if (_spilled.Count == 0) return [];
        (Item, int)[] all = [.. _spilled];
        _spilled.Clear();
        return all;
    }

    /// <summary>Whether something lying in the world is near enough to pick up.</summary>
    public bool IsBeside(DimensionId id, double x, double feet) => Here == id && AreClose((x, feet), (Body.X, Body.Feet));

    internal static bool AreClose((double X, double Feet) one, (double X, double Feet) other) => Math.Abs(Land.Between(one.X, other.X)) < 1.8 && Math.Abs(one.Feet - other.Feet) < 2.5;

    /// <summary>The land under your feet, if it is somebody's.</summary>
    public Stronghold? Ground => _claims.At(Here, Body.Column);

    /// <summary>
    /// The land they are on, if it is theirs and they are near enough to a claim stone on it to have what stands there mended.
    /// That is not arm's length, since the stone may be under a good deal of earth by then.
    /// </summary>
    public Stronghold? AtStone =>
        Fallen <= 0 && Ground is { IsCommon: false } land && IsTheirs(land) && land.Claims.Any(c => Math.Abs(Land.Between(Body.X, c.X + 0.5)) <= MendsAcross && Math.Abs(Body.Feet - c.Row) <= MendsUp) ? land : null;

    /// <summary>Whether land is their own, or their team's.</summary>
    public bool IsTheirs(Stronghold land) => _claims.IsTheirs(Name, land);

    /// <summary>Everyone in their team, themselves too. Empty if they are on their own.</summary>
    public IReadOnlyList<string> Team => _claims.Teams.Of(Name);

    /// <summary>What would come of setting their claim stone down at a spot, or null if it can't be put there at all.</summary>
    public (ClaimOutcome Outcome, Stronghold? Land)? ForeseeClaim(Spot spot) =>
        !CanPlace(spot, Tile.ClaimStone) ? null : Curtain.IsWhole ? WouldClaim(spot) : (ClaimOutcome.InShadow, null);

    /// <summary>Land with little left of it that isn't corrupted is nobody's to claim.</summary>
    private (ClaimOutcome Outcome, Stronghold? Land) WouldClaim(Spot spot) => _lands.Blight.IsLost(Here, spot.X) ? (ClaimOutcome.Blighted, null) : _claims.Foresee(Name, Here, spot.X, spot.Row);

    /// <summary>The claim at a spot, if the stone standing there is a teammate's. Only they may take it up.</summary>
    public Claim? TeammatesStone(Spot spot) =>
        TileAt(spot.X, spot.Row) == Tile.ClaimStone && _claims.At(Curtain.At(spot.X), spot.X)?.StoneAt(spot.X, spot.Row) is { } claim && claim.Holder != Name && _claims.Teams.AreTogether(claim.Holder, Name) ? claim : null;

    /// <summary>Whether something in hand can be put somewhere. With a wire cutter in hand, that is wire.</summary>
    /// <param name="isApart">They don't mean it to be part of any machine it touches.</param>
    public bool CanPlace(Spot spot, Item item, bool isApart = false) =>
        spot.Row is > 0 and < Column.Height && Near(spot) && MayBuildAt(spot) && item switch
        {
            { AsTile: { } tile } => CanSet(spot, tile, isApart),
            { AsPart: { } part } => CanFit(spot, part),
            _ => item == Item.Cutter && CanWire(spot),
        };

    /// <summary>Whether a block put here would be part of something that moves.</summary>
    public bool WouldRide(Spot spot, Item item) => item.AsTile is { } tile && JointAt(spot, tile) is not null && CanPlace(spot, item);

    private bool MayBuildAt(Spot spot) => _claims.MayBuild(Name, Curtain.At(spot.X), spot.X);

    private bool CanSet(Spot spot, Tile tile, bool isApart)
    {
        // A block can be set in lava as it can in water, so a lake of it can be bridged.
        if (!tile.IsPlaceable() || Has(tile) == 0 || (tile.IsSolid() && Body.Covers(spot)) || TileAt(spot.X, spot.Row) is var at && !at.IsOpen() && at != Tile.Lava) return false;
        if (Machinery.IsInUse(_lands, Curtain.At(spot.X), spot)) return false;
        if (!isApart && JointAt(spot, tile) is not null) return true;
        // Nothing goes in front of a button or in the way of whatever runs on a track. Behind anything else there is only a wall.
        return tile is not (Tile.Platform or Tile.Cart) && FittingAt(spot).Part == Part.None && Leans(spot, tile);
    }

    /// <summary>Tracks, buttons and rotators want something to hold on to, and nothing in front of them.</summary>
    private bool CanFit(Spot spot, Part part)
    {
        var (column, id) = (ColumnAt(spot.X), Curtain.At(spot.X));
        var (tile, fitting) = (column[spot.Row], column.FittingAt(spot.Row));
        if (Pack[part] == 0 || part == Part.Wire) return false;
        if (part == Part.BackWall) return !column.HasWall(spot.Row) && !tile.IsSolid() && Beside(spot).Any(s => TileAt(s.X, s.Row).IsSolid() || ColumnAt(s.X).HasWall(s.Row));
        if (!Character.IsBuilder || fitting.Part != Part.None || !tile.IsOpen() || Machinery.IsInUse(_lands, id, spot)) return false;
        if (part.IsTrack())
        {
            var layout = _lands.LayoutOf(id);
            if (!Track.CanGoOn(layout.PartAt, spot, part) || Track.Beside(part, spot).Any(s => layout.PartAt(s.X, s.Row) == part && Machinery.IsBusy(_lands, id, s))) return false;
        }
        return (part.Hangs() && column.HasWall(spot.Row)) || ((part.Stands() || part.IsUnderfoot()) && IsFirm(spot with { Row = spot.Row + 1 })) || (part.IsUnderfoot() && IsFirm(spot with { Row = spot.Row - 1 }));

        // Not something that may be gone in a moment.
        bool IsFirm(Spot s) => ColumnAt(s.X) is var c && c[s.Row].IsSolid() && !c.IsCarried(s.Row);
    }

    /// <summary>Wire runs over a wall, or behind anything that isn't air.</summary>
    private bool CanWire(Spot spot) =>
        IsWiring && Pack[Part.Wire] > 0 && ColumnAt(spot.X) is var column && !column.FittingAt(spot.Row).HasWire && (column.HasWall(spot.Row) || !column[spot.Row].IsOpen());

    /// <summary>
    /// What a block would join if it were put here. A platform or a cart goes on a track, or widens one that is there. Any
    /// other block goes on top of what a platform or a cart carries, on a rotator, or against whatever a rotator turns.
    /// </summary>
    private Joint? JointAt(Spot spot, Tile tile)
    {
        if (!Character.IsBuilder || !Machine.CanCarry(tile)) return null;
        var id = Curtain.At(spot.X);
        var layout = _lands.LayoutOf(id);
        if (tile is Tile.Platform or Tile.Cart)
        {
            var kind = tile == Tile.Cart ? MachineKind.Cart : MachineKind.Platform;
            var isOnTrack = layout.PartAt(spot.X, spot.Row) == Machine.PartFor(kind);
            foreach (var way in new[] { -1, 1 })
                // A cart's next column may be a step up or down, wherever the track goes.
                foreach (var step in kind == MachineKind.Cart ? new[] { 0, -1, 1 } : [0])
                    if (CarriedAt(id, new Spot(spot.X + way, spot.Row + step)) is var (wide, beside) && wide.Kind == kind && wide.Pieces[beside] == tile && (kind == MachineKind.Platform || (isOnTrack && beside.Dy == 0)))
                        return Onto(wide, (beside.Dx - way, beside.Dy));
            return isOnTrack ? new Joint(null, kind, spot, false, (0, 0)) : null;
        }
        if (CarriedAt(id, spot with { Row = spot.Row + 1 }) is var (under, below) && under.RunsOnTrack) return Onto(under, (below.Dx, below.Dy - 1));
        // Furniture has to stand on something, and what a rotator turns doesn't keep still under it.
        if (tile.IsFurniture()) return null;
        if (layout.PartAt(spot.X, spot.Row) is var pin && pin.IsOnWall()) return MachineAt(id, spot) is { } full ? Onto(full, (0, 0)) : new Joint(null, Machine.KindOn(pin), spot, false, (0, 0));
        foreach (var next in Beside(spot))
            if (CarriedAt(id, next) is var (turning, beside) && !turning.RunsOnTrack)
            {
                // It is put where it is seen, but kept as it would be if the bridge were down.
                var (dx, dy) = Machine.Turned((spot.X - next.X, spot.Row - next.Row), turning.Motion.IsTurned ? -turning.Motion.Way : 0);
                return Onto(turning, (beside.Dx + dx, beside.Dy + dy));
            }
        foreach (var next in Beside(spot))
        {
            if (layout.PartAt(next.X, next.Row) is var hinge && !hinge.IsUnderfoot()) continue;
            var off = (spot.X - next.X, spot.Row - next.Row);
            if (MachineAt(id, next) is not { } gate) return new Joint(null, Machine.KindOn(hinge), next, off.Item1 == 0, off);
            if (gate.IsShown && gate.IsUpright == (off.Item1 == 0)) return Onto(gate, off);
        }
        return null;

        Joint? Onto(Machine machine, (int Dx, int Dy) off)
        {
            if (machine.Pieces.Count >= Machine.Most || machine.Pieces.ContainsKey(off) || !Machine.CanReach(machine.Kind, off)) return null;
            // A bridge that is up has to have room to come down again.
            var home = machine.SquareOf(off, layout, machine.Motion.At, 0);
            if (machine.Motion.IsTurned && (home.Row is < 1 or >= Column.Height || !_lands.At(id, home.X)[home.Row].IsOpen() || !_claims.MayBuild(Name, id, home.X) || Machinery.IsInUse(_lands, id, home))) return null;
            return machine is { RunsOnTrack: false, IsPinned: false } && off is (0, 0) ? null : new Joint(machine, machine.Kind, machine.Motion.At, machine.IsUpright, off);
        }
    }

    private static IEnumerable<Spot> Beside(Spot s) => [s with { Row = s.Row + 1 }, s with { Row = s.Row - 1 }, s with { X = s.X - 1 }, s with { X = s.X + 1 }];

    private (Machine Machine, (int Dx, int Dy) Off)? CarriedAt(DimensionId id, Spot spot) => _lands.At(id, spot.X).IsCarried(spot.Row) ? _lands.CarriedAt(id, spot) : null;

    /// <summary>What hangs from a rotator, whichever way it is turned.</summary>
    private Machine? MachineAt(DimensionId id, Spot rotator) => _lands.Machines.In(id).FirstOrDefault(m => !m.RunsOnTrack && m.Motion.At == Track.Folded(rotator));

    /// <summary>Whether a button can be pressed here, or a detector told what to look for. Like a door, they do as whoever may build there says, and nobody else.</summary>
    public bool CanWork(Spot spot) => Fallen <= 0 && spot.Row is >= 0 and < Column.Height && Near(spot) && MayBuildAt(spot) && TileAt(spot.X, spot.Row).IsOpen() && FittingAt(spot).Part is var part && (part == Part.Button || (part.IsDetector() && Character.IsBuilder));

    public bool CanDig(Spot spot) => MightDig(spot) && !IsTooHard(spot);

    /// <summary>What is missing, if a better tool, or being able to use one, is all that stands in the way of digging here.</summary>
    public (Gear Tool, Grade Least)? Lacks(Spot spot) =>
        MightDig(spot) && IsTooHard(spot) && Tools.For(TileAt(spot.X, spot.Row)) is { Least: { } least } need ? (need.Tool, least) : null;

    /// <summary>Seconds to dig a square out with the best tool they carry. Someone else's land is hard going.</summary>
    public double DigTime(Spot spot) =>
        (Front(spot) switch
        {
            Layer.Tile when TileAt(spot.X, spot.Row) is var tile && tile.DigTime() is { } seconds => seconds * Tools.Toil(tile, Pack, Character),
            Layer.Part => FittingAt(spot).Part.DigTime(),
            Layer.Wall => Part.BackWall.DigTime(),
            Layer.Wire => Part.Wire.DigTime(),
            _ => double.PositiveInfinity,
        }) * (Allows(_claims.MayBuild, spot) ? 1 : ClaimBook.SiegeSlowness);

    /// <summary>What digging in a square would take: what fills it, or else what is on the wall, or else the wall. A wire cutter takes nothing but wire.</summary>
    private Layer? Front(Spot spot)
    {
        var (tile, fitting) = (TileAt(spot.X, spot.Row), FittingAt(spot));
        if (IsWiring) return fitting.HasWire ? Layer.Wire : null;
        if (!tile.IsOpen()) return tile.DigTime() is null ? null : Layer.Tile;
        return fitting.Part != Part.None ? Layer.Part : fitting.HasWall ? Layer.Wall : null;
    }

    /// <summary>The best bench of a kind within reach, if there is one. Anyone may work at anyone's.</summary>
    public (Spot Spot, int Level)? BenchNear(Station station)
    {
        (Spot Spot, int Level)? best = null;
        var (x, row) = (Body.Column, (int)Math.Floor(Body.Waist));
        for (var c = x - BenchReach; c <= x + BenchReach; c++)
        {
            var column = ColumnAt(c);
            for (var r = row - BenchReach; r <= row + BenchReach; r++)
                if (column[r].Bench() is var (kind, level) && kind == station && level > (best?.Level ?? 0)) best = (new Spot(c, r), level);
        }
        return best;
    }

    /// <summary>Whether a bench good enough for something is near enough to make it at.</summary>
    public bool IsAtBenchFor(Recipe recipe) => recipe.At == Station.Hands || BenchNear(recipe.At)?.Level >= recipe.Level;

    internal bool TryMake(Recipe recipe)
    {
        if (Fallen > 0 || !IsAtBenchFor(recipe) || !Character.CanMake(recipe) || !Pack.TryTake(recipe.Needs)) return false;
        Pack.Add(recipe.Makes, recipe.Count);
        return true;
    }

    /// <summary>Betters the best bench of a kind within reach by one level. Returns the level it came to, or null if it couldn't be done.</summary>
    internal int? TryUpgrade(Station station)
    {
        if (Fallen > 0 || BenchNear(station) is not var (spot, level) || level >= Craft.TopLevel(station)) return null;
        if (!_claims.MayBuild(Name, Curtain.At(spot.X), spot.X) || !Pack.TryTake(Craft.Upgrade(station, level + 1))) return null;
        Change(spot, Craft.Bench(station, level + 1));
        return level + 1;
    }

    /// <summary>What there is in a square to put things in, if anything.</summary>
    public StoreKind? StoreAt(Spot spot) => ChestBook.KindAt(ColumnAt(spot.X), spot.Row);

    /// <summary>A chest, like a door, opens to whoever may build there. Anyone else has to break it.</summary>
    public bool CanOpen(Spot spot) => Fallen <= 0 && Near(spot) && StoreAt(spot) is not null && Allows(_claims.MayBuild, spot);

    /// <summary>Whose land a chest is on, if either half of it is on anybody's.</summary>
    public Stronghold? LandOf(Chest chest) => _claims.At(chest.Dimension, chest.X) ?? (chest.IsDouble ? _claims.At(chest.Dimension, chest.X + 1) : null);

    /// <summary>The nearest chest they could open, or button they could press. Whatever only wants coal comes last: it is always close to the button that is wanted far more often.</summary>
    public Spot? UsefulNear()
    {
        var (x, row, reach) = (Body.Column, (int)Math.Floor(Body.Waist), (int)Math.Ceiling(ArmsLength));
        var spots = from off in Enumerable.Range(-reach, 2 * reach + 1)
                    from up in Enumerable.Range(-reach, 2 * reach + 1)
                    orderby off * off + up * up
                    select new Spot(x + off, row + up);
        Spot? last = null;
        foreach (var spot in spots)
            if (CanOpen(spot) && StoreAt(spot) is StoreKind.Cart or StoreKind.Burner) last ??= spot;
            else if (CanOpen(spot) || (CanWork(spot) && FittingAt(spot).Part == Part.Button)) return spot;
        return last;
    }

    /// <summary>Opens the chest at a spot, or with none, shuts the one that is open.</summary>
    internal void Open(Spot? at) => Opened = at is { } spot && CanOpen(spot) ? _chests.Of(_lands, Curtain.At(spot.X), spot) : null;

    /// <summary>Puts so many of something into the open chest, or as many as they have and it has room for.</summary>
    internal void PutIn(Item item, int count)
    {
        if (Opened is not { } chest || !IsStillOpen(chest) || !chest.Takes(item)) return;
        count = Math.Min(count, Math.Min(Pack[item], chest.RoomFor(item)));
        if (count > 0 && Pack.TryTake(item, count)) chest.Add(item, count);
    }

    /// <summary>Takes so many of something out of the open chest, or as many as there are and they can carry.</summary>
    internal void TakeOut(Item item, int count)
    {
        if (Opened is not { } chest || !IsStillOpen(chest)) return;
        count = Math.Min(count, Math.Min(RoomFor(item), chest.Holds.GetValueOrDefault(item)));
        if (count > 0 && chest.TryTake(item, count)) Pack.Add(item, count);
    }

    /// <summary>Everyone near enough in shadow to be seen, and how clearly.</summary>
    public IEnumerable<(Sighting Who, float Clarity)> InSight(IEnumerable<Sighting> others) =>
        from who in others
        let clarity = Sight.Between(Here, who.Dimension)
        where clarity > 0
        select (who, clarity);

    private void TryPlace(Spot spot, Item item, bool isApart)
    {
        if (item == Tile.ClaimStone)
        {
            PlaceClaim(spot);
            return;
        }
        if (!CanPlace(spot, item, isApart)) return;
        var id = Curtain.At(spot.X);
        if (item == Item.Cutter)
        {
            if (Pack.TryTake(Part.Wire)) Fit(spot, FittingAt(spot).Wire(true));
        }
        else if (!Pack.TryTake(item)) return;
        else if (item.AsPart is { } part) Fit(spot, part == Part.BackWall ? FittingAt(spot).Wall(true) : FittingAt(spot).With(part));
        else if (item.AsTile is not { } tile) return;
        else if (!isApart && JointAt(spot, tile) is { } joint) _lands.Join(id, joint, tile);
        else if (tile == Tile.Chest) SetDownChest(spot);
        else Change(spot, tile);
    }

    private void Fit(Spot spot, Fitting fitting) => _lands.Fit(Curtain.At(spot.X), spot.X, spot.Row, fitting);

    /// <summary>
    /// Beside a chest that stands alone, the two become one. Not across a border, or half of it would be on land where
    /// others may dig.
    /// </summary>
    private void SetDownChest(Spot spot)
    {
        var id = Curtain.At(spot.X);
        // Asked of its own dimension, because the next column may be showing another.
        bool StandsAlone(int x) => _lands.At(id, x) is var column && column[spot.Row] == Tile.Chest && !column.IsCarried(spot.Row) && _claims.At(id, x) == _claims.At(id, spot.X);
        var west = StandsAlone(spot.X - 1) ? spot.X - 1 : StandsAlone(spot.X + 1) ? spot.X : (int?)null;
        if (west is not { } half)
        {
            Change(spot, Tile.Chest);
            return;
        }
        _lands.Change(id, half, spot.Row, Tile.ChestWest);
        _lands.Change(id, half + 1, spot.Row, Tile.ChestEast);
        _chests.Join(id, half, spot.Row);
    }

    private void PlaceClaim(Spot spot)
    {
        if (Has(Tile.ClaimStone) == 0)
        {
            Claimed = ClaimOutcome.StoneInUse;
            return;
        }
        // On someone else's land it can't be placed at all, but they should be told why.
        var taken = _claims.MayBuild(Name, Curtain.At(spot.X), spot.X) ? (ClaimOutcome?)null : ClaimOutcome.TooClose;
        if (taken is null && !CanPlace(spot, Tile.ClaimStone)) return;
        Claimed = taken ?? (Curtain.IsWhole ? WouldClaim(spot).Outcome : ClaimOutcome.InShadow);
        if (Claimed == ClaimOutcome.Granted && _claims.Place(Name, Here, spot.X, spot.Row) == ClaimOutcome.Granted) Change(spot, Tile.ClaimStone);
    }

    private void Dig(Spot? target, double dt)
    {
        if (target is not { } spot || !CanDig(spot))
        {
            (_dug, Digging) = (0, null);
            return;
        }
        if (Digging?.Spot != spot) _dug = 0;
        _dug += dt;
        var tile = TileAt(spot.X, spot.Row);
        var whole = DigTime(spot);
        Digging = (spot, Math.Min(1, _dug / whole));
        if (_dug < whole) return;

        (_dug, Digging) = (0, null);
        if (Front(spot) is { } layer and not Layer.Tile) TakeDown(spot, layer);
        else if (CarriedAt(Curtain.At(spot.X), spot) is var (machine, off)) TakeOff(spot, machine, off);
        else if (tile == Tile.Trunk) Fell(spot);
        else Take(spot);
    }

    /// <summary>Takes something off a wall, or the wall itself. A rotator comes away with all that hung from it.</summary>
    private void TakeDown(Spot spot, Layer layer)
    {
        var (id, fitting) = (Curtain.At(spot.X), FittingAt(spot));
        if (layer == Layer.Part && fitting.Part.IsRotator() && MachineAt(id, spot) is { } machine)
            while (machine.Pieces.Count > 0) TakeOff(spot, machine, machine.Pieces.Keys.Order().First());
        if (layer == Layer.Part && fitting.Part is Part.Burner or Part.Grinder) Gain(_chests.Break(id, spot), spot, false);
        Gain(layer switch { Layer.Wire => Part.Wire, Layer.Wall => Part.BackWall, _ => fitting.Part.Yield() });
        Fit(spot, layer switch { Layer.Wire => fitting.Wire(false), Layer.Wall => fitting.Wall(false), _ => fitting.With(Part.None) });
    }

    /// <summary>Takes a block off a machine, and with it every other that only hung on by it, as a tree comes down above the cut.</summary>
    private void TakeOff(Spot spot, Machine machine, (int Dx, int Dy) off)
    {
        foreach (var (piece, tile) in _lands.Detach(machine, off))
        {
            Gain(tile.Yield());
            if (tile.IsChest() || (tile == Tile.Cart && piece == Machine.First)) Gain(_chests.BreakOff(machine.Number, piece), spot, false);
        }
    }

    /// <summary>Cut a trunk and all of it above the cut comes down.</summary>
    private void Fell(Spot cut)
    {
        for (var row = cut.Row; row >= 0 && TileAt(cut.X, row) == Tile.Trunk; row--) Take(cut with { Row = row });
    }

    private void Take(Spot spot)
    {
        var (column, tile) = (ColumnAt(spot.X), TileAt(spot.X, spot.Row));
        // A stone goes back to its owner and not to whoever broke it.
        if (tile == Tile.ClaimStone) ReturnStone(spot);
        else if (column.IsEcho(spot.Row)) DugEcho = true;
        else
        {
            Gain(tile.Yield());
            // Dirt that somebody has moved has nothing growing on it.
            if (tile == Tile.Turf && column.IsNatural(spot.Row)) Gain(Good.Fiber);
        }
        if (tile.IsChest()) Empty(spot, tile);
        // Digging into a lake lets the lake in. Water doesn't flow any further than this yet.
        Change(spot, TileAt(spot.X, spot.Row - 1) == Tile.Water ? Tile.Water : Tile.Air);
        // Nothing holds up a tree whose ground is gone.
        if (TileAt(spot.X, spot.Row - 1) == Tile.Trunk && TileAt(spot.X, spot.Row).IsOpen()) Fell(spot with { Row = spot.Row - 1 });
    }

    /// <summary>What was in a chest comes away with it, what is worth most first. Half a double chest leaves the other half, with all that still fits.</summary>
    private void Empty(Spot spot, Tile tile)
    {
        var id = Curtain.At(spot.X);
        Gain(_chests.Break(id, spot.X, spot.Row, tile), spot, tile.OtherHalf() is not null);
        if (tile.OtherHalf() is { } off && _lands.At(id, spot.X + off)[spot.Row].OtherHalf() == -off) _lands.Change(id, spot.X + off, spot.Row, Tile.Chest);
    }

    private void Gain(IReadOnlyList<(Item Item, int Count)> held, Spot from, bool halfIsLeft)
    {
        foreach (var (item, count) in held.OrderByDescending(h => h.Item))
        {
            Gain(item, count);
            Emptied = (halfIsLeft, _claims.At(Curtain.At(from.X), from.X));
        }
    }

    private void ReturnStone(Spot spot)
    {
        if (_claims.At(Curtain.At(spot.X), spot.X) is not { } land || land.StoneAt(spot.X, spot.Row) is not { } claim || !_claims.Remove(claim.Holder)) return;
        Unclaimed = (claim, land.Wide - (land.Without(claim.Holder)?.Wide ?? 0));
    }

    /// <summary>A change belongs to the dimension of the column it was made in, even when the next column is somewhere else.</summary>
    private void Change(Spot spot, Tile tile) => _lands.Change(Curtain.At(spot.X), spot.X, spot.Row, tile);

    /// <summary>A door is no obstacle to whoever may build there: on claimed land its holders and their team, and on wild land anyone.</summary>
    private Tile PassableAt(int x, int row) => TileAt(x, row) is var tile && tile == Tile.Door && _claims.MayBuild(Name, Curtain.At(x), x) ? Tile.Air : tile;

    private bool IsTooHard(Spot spot) => Front(spot) == Layer.Tile && ColumnAt(spot.X) is var column && !Tools.CanBreak(column[spot.Row], column.IsNatural(spot.Row), Pack, Character);

    private bool MightDig(Spot spot) =>
        spot.Row is >= 0 and < Column.Height && Near(spot) && Front(spot) is { } layer && Allows(_claims.MayDig, spot) && (layer != Layer.Tile || TeammatesStone(spot) is null)
        && (layer != Layer.Part || !Machinery.IsBusy(_lands, Curtain.At(spot.X), spot));

    /// <summary>Whether a rule about land allows them something at a square. A double chest is on the land of both its halves.</summary>
    private bool Allows(Func<string, DimensionId, int, bool> rule, Spot spot) =>
        Curtain.At(spot.X) is var id && rule(Name, id, spot.X) && (TileAt(spot.X, spot.Row).OtherHalf() is not { } off || rule(Name, id, spot.X + off));

    /// <summary>The chest is still there, still theirs to open and still in reach, and shadow hasn't come between.</summary>
    private bool IsStillOpen(Chest chest)
    {
        if (chest.IsGone) return false;
        for (var half = 0; half < (chest.IsDouble ? 2 : 1); half++)
        {
            var x = Body.Column + Land.Between(Body.Column, chest.X + half);
            if (Curtain.At(x) == chest.Dimension && CanOpen(new Spot(x, chest.Row))) return true;
        }
        return false;
    }

    /// <summary>In the light of a lamp that is lit, which corruption keeps out of.</summary>
    internal bool IsInLight()
    {
        var (middle, waist) = (Body.Column, (int)Body.Waist);
        for (var x = middle - LampReach; x <= middle + LampReach; x++)
        {
            var column = ColumnAt(x);
            for (var row = Math.Max(0, waist - LampReach); row <= Math.Min(Column.Height - 1, waist + LampReach); row++)
                if (column[row] == Tile.Lamp && (x - middle) * (x - middle) + (row - waist) * (row - waist) <= LampReach * LampReach && IsLit(new Spot(x, row))) return true;
        }
        return false;
    }

    /// <summary>Within arm's length.</summary>
    public bool Near(Spot s)
    {
        var (dx, dy) = (s.X + 0.5 - Body.X, s.Row + 0.5 - Body.Waist);
        return dx * dx + dy * dy <= ArmsLength * ArmsLength;
    }

    /// <summary>Things are built against something: a neighbour, or the back wall of a cave. Furniture wants a floor, and a ladder can go on from a ladder.</summary>
    private bool Leans(Spot s, Tile tile) =>
        tile.IsFurniture() ? TileAt(s.X, s.Row + 1).IsSolid()
        : (tile == Tile.Ladder && (TileAt(s.X, s.Row + 1) == Tile.Ladder || TileAt(s.X, s.Row - 1) == Tile.Ladder)) || ColumnAt(s.X).HasWall(s.Row)
        || TileAt(s.X, s.Row + 1).IsSolid() || TileAt(s.X, s.Row - 1).IsSolid()
        || TileAt(s.X - 1, s.Row).IsSolid() || TileAt(s.X + 1, s.Row).IsSolid();

    private static double StandingAt(Lands lands, DimensionId id, int x)
    {
        var row = Column.Height;
        for (var c = x - 1; c <= x + 1; c++) row = Math.Min(row, lands.At(id, c).Surface);
        return row;
    }
}

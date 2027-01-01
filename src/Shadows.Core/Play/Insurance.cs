using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What it costs to insure a building, in paper money.</summary>
public static class Premium
{
    /// <summary>Squares of building that one paper money insures.</summary>
    public const int SquaresEach = 20;

    public static int CountFor(int squares) => Math.Max(1, (squares + SquaresEach - 1) / SquaresEach);

    public static IReadOnlyList<(Item Item, int Count)> Of(BuildingShape shape) => [(Good.Money, CountFor(shape.Squares.Count))];
}

/// <summary>An insured building, kept as it was when it was appraised. The card that names it is an <see cref="Item"/>.</summary>
public sealed record Policy(string Holder, DimensionId Dimension, Spot At, BuildingShape Shape)
{
    public int Squares => Shape.Squares.Count;
    public IReadOnlyList<(Item Item, int Count)> Fee => Premium.Of(Shape);
}

/// <summary>What is on every insurance card there is. Like a sealed card, the thing is only a number.</summary>
public sealed class PolicyBook
{
    public const int Most = Item.MostPolicies;
    private readonly SortedDictionary<int, Policy> _all = [];
    private int _next;

    internal IReadOnlyDictionary<int, Policy> All => _all;

    /// <summary>What a card is for, if it is one that has been issued.</summary>
    public Policy? this[Item item] => item.AsPolicy is { } number ? _all.GetValueOrDefault(number) : null;

    /// <summary>Makes another. Null if there are as many as there can be.</summary>
    internal Item? Make(Policy policy)
    {
        if (_all.Count >= Most) return null;
        while (_all.ContainsKey(_next)) _next = (_next + 1) % Most;
        var item = Item.Policy(_next);
        _all[_next] = policy;
        _next = (_next + 1) % Most;
        return item;
    }

    /// <summary>It has been claimed, and isn't anything any more.</summary>
    internal void Spend(Item item)
    {
        if (item.AsPolicy is { } number) _all.Remove(number);
    }

    /// <summary>Takes a save's or a host's word for what is on one.</summary>
    internal bool Restore(int number, Policy policy)
    {
        if (number is < 0 or >= Most || !IsSound(policy)) return false;
        _all[number] = policy;
        return true;
    }

    internal static bool IsSound(Policy policy) =>
        policy.Holder.Length is > 0 and <= Realm.LongestName && policy.Dimension.Code < DimensionId.Count
        && policy.At is { X: >= 0 and < Land.Width, Row: >= 0 and < Column.Height } && policy.Shape.IsSound
        && policy.Shape.Machines.Count <= policy.Shape.Fittings.Count
        && policy.Shape.Machines.All(m => m.Dimension == policy.Dimension && (m.IsSettled || !m.RunsOnTrack)
            && policy.Shape.Fittings.Any(f => f.At == m.Motion.At && f.Fitting.Part == Machine.PartFor(m.Kind)));
}

/// <summary>Where an insurance is in what it takes to get one.</summary>
internal enum InsuranceStage : byte
{
    /// <summary>Asked for at the town, and whoever asked has yet to stand at their building.</summary>
    Asked,
    /// <summary>Somebody is looking the building over.</summary>
    Appraising,
    /// <summary>The price has been named, and the salesman is waiting to be paid.</summary>
    Quoted,
}

/// <summary>One insurance that is under way.</summary>
/// <param name="At">The building's first square, which tells it from any other.</param>
/// <param name="Stand">Where the appraiser or the salesman stands.</param>
/// <param name="Visit">Which of all the visitors it is that came for this.</param>
/// <param name="Shape">What the building was, once it has been appraised.</param>
internal sealed record InsuranceRequest(string Player, InsuranceStage Stage, DimensionId Dimension, Spot At, Spot Stand, int Visit, BuildingShape? Shape);

internal sealed record InsurersState(IReadOnlyList<InsuranceRequest> Requests);

/// <summary>
/// The town's insurance agent, and the people they send. Anybody who owns land may ask for a building to be appraised.
/// When they are back at it, an assessor comes and looks it over for a while, and then a salesman comes with the price.
/// Paid, the building is kept as a plan and a card is handed over that brings it all back if anything ever becomes of it.
/// </summary>
internal sealed class Insurers(Lands lands, ClaimBook claims, Vendors vendors, Decay decay, PolicyBook policies, Action<string, Notice> tell, Action<Traveller> spill)
{
    /// <summary>Seconds an assessor spends looking a building over.</summary>
    public const double AppraiseTime = 15;
    /// <summary>Seconds a salesman waits to be paid.</summary>
    public const double SalesmanTime = 180;

    private sealed class Asking(string player)
    {
        public string Player { get; } = player;
        public InsuranceStage Stage { get; set; }
        public DimensionId Dimension { get; set; }
        public Spot At { get; set; }
        public Spot Stand { get; set; }
        public int Visit { get; set; } = -1;
        public BuildingShape? Shape { get; set; }

        public Asking(InsuranceRequest state) : this(state.Player)
        {
            (Stage, Dimension, At, Stand, Visit, Shape) = (state.Stage, state.Dimension, state.At, state.Stand, state.Visit, state.Shape);
        }
    }

    private readonly Dictionary<string, Asking> _requests = new(StringComparer.Ordinal);

    public InsurersState State
    {
        get => new([.. _requests.Values.OrderBy(r => r.Player, StringComparer.Ordinal).Select(r => new InsuranceRequest(r.Player, r.Stage, r.Dimension, r.At, r.Stand, r.Visit, r.Shape))]);
        set
        {
            _requests.Clear();
            foreach (var request in value.Requests) _requests[request.Player] = new Asking(request);
        }
    }

    public static bool IsSound(InsurersState state) =>
        state.Requests.Count <= 1000 && state.Requests.Select(r => r.Player).Distinct().Count() == state.Requests.Count
        && state.Requests.All(r => r.Player.Length is > 0 and <= Realm.LongestName && Enum.IsDefined(r.Stage)
            && (r.Stage == InsuranceStage.Asked
                ? r.Shape is null && r.Visit == -1
                : r.Dimension.Code < DimensionId.Count && IsSomewhere(r.At) && IsSomewhere(r.Stand) && r.Visit >= 0
                    && (r.Stage == InsuranceStage.Quoted ? r.Shape is { IsSound: true } : r.Shape is null)));

    private static bool IsSomewhere(Spot spot) => spot is { X: >= 0 and < Land.Width, Row: >= 0 and < Column.Height };

    /// <summary>Somebody at the town agent has asked for their building to be appraised.</summary>
    public void Request(Traveller t)
    {
        if (t.Journey.Fallen > 0) return;
        if (_requests.TryGetValue(t.Name, out var old) && old.Visit >= 0) vendors.Remove(old.Visit);
        _requests[t.Name] = new Asking(t.Name);
        tell(t.Name, new Notice(NoticeKind.InsuranceAsked));
    }

    /// <summary>Nobody is at the building to be appraised yet, so nothing happens. Once they are, the assessor comes.</summary>
    public void Step(IReadOnlyList<Traveller> people, double dt)
    {
        if (_requests.Count == 0) return;
        foreach (var req in _requests.Values.ToArray())
        {
            if (req.Stage == InsuranceStage.Asked)
            {
                if (people.FirstOrDefault(p => p.Name == req.Player && p.Journey.Fallen <= 0) is not { } t) continue;
                if (FindBuilding(t) is not var (id, building)) continue;
                var stand = StandNear(id, t.Journey.Body.X, t.Journey.Body.Feet);
                var vendor = vendors.Call(VendorKind.Appraiser, id, stand, AppraiseTime);
                (req.Stage, req.Dimension, req.At, req.Stand, req.Visit) = (InsuranceStage.Appraising, id, building.Corner, stand, vendor.Visit);
                tell(req.Player, new Notice(NoticeKind.AppraisalStarted));
            }
            else if (req.Stage == InsuranceStage.Appraising)
            {
                if (vendors.Here.Any(v => v.Visit == req.Visit && v.Kind == VendorKind.Appraiser)) continue;
                var building = lands.BuildingsIn(req.Dimension).FirstOrDefault(b => b.Corner == req.At && !b.IsFallen && decay.CanDecay(req.Dimension, b));
                if (building is null || decay.Blueprint(req.Dimension, building) is not { } shape)
                {
                    _requests.Remove(req.Player);
                    tell(req.Player, new Notice(NoticeKind.InsuranceLapsed, A: 1));
                    continue;
                }
                var salesman = vendors.Call(VendorKind.Salesman, req.Dimension, req.Stand, SalesmanTime);
                (req.Stage, req.Shape, req.Visit) = (InsuranceStage.Quoted, shape, salesman.Visit);
                var fee = Premium.Of(shape);
                tell(req.Player, new Notice(NoticeKind.InsuranceQuoted, A: fee[0].Count));
            }
            else if (req.Stage == InsuranceStage.Quoted && !vendors.Here.Any(v => v.Visit == req.Visit && v.Kind == VendorKind.Salesman))
            {
                _requests.Remove(req.Player);
                tell(req.Player, new Notice(NoticeKind.InsuranceLapsed));
            }
        }
    }

    /// <summary>Somebody pays the salesman what they asked, and is given a card for what was appraised.</summary>
    public void Pay(Traveller t)
    {
        if (t.Journey.Fallen > 0 || !_requests.TryGetValue(t.Name, out var req) || req.Stage != InsuranceStage.Quoted || req.Shape is not { } shape) return;
        if (vendors.Here.FirstOrDefault(v => v.Visit == req.Visit && v.Kind == VendorKind.Salesman) is not { } salesman)
        {
            _requests.Remove(t.Name);
            tell(t.Name, new Notice(NoticeKind.InsuranceLapsed));
            return;
        }
        if (t.Journey.Here != salesman.Dimension || Math.Abs(Land.Between(salesman.At.X + 0.5, t.Journey.Body.X)) > Vendors.EarShot
            || Math.Abs(salesman.At.Row + 1 - t.Journey.Body.Feet) > Vendors.EarShot) return;
        var fee = Premium.Of(shape);
        var lacks = Math.Max(0, fee[0].Count - t.Journey.Pack[fee[0].Item]);
        if (lacks > 0)
        {
            tell(t.Name, new Notice(NoticeKind.InsuranceLacks, A: lacks));
            return;
        }
        if (policies.Make(new Policy(t.Name, req.Dimension, req.At, shape)) is not { } card) return;
        t.Journey.Pack.TryTake(fee);
        t.Journey.Gain(card, 1);
        vendors.Remove(req.Visit);
        _requests.Remove(t.Name);
        tell(t.Name, new Notice(NoticeKind.Insured));
        spill(t);
    }

    private (DimensionId Id, Building Building)? FindBuilding(Traveller t)
    {
        var j = t.Journey;
        var land = claims.At(j.Here, j.Body.Column);
        if (land is null || !claims.IsTheirs(t.Name, land)) return null;
        foreach (var building in lands.BuildingsIn(j.Here))
            if (!building.IsFallen && building.Decay <= 1 && land.Covers(building.Middle) && building.IsNear(j.Body.X, j.Body.Feet) && decay.CanDecay(j.Here, building))
                return (j.Here, building);
        return null;
    }

    private static readonly int[] StandOffsets = [2, -2, 3, -3, 1, -1, 4, -4, 0];

    /// <summary>Somewhere close by at the same height that somebody can stand, to watch the building from.</summary>
    private Spot StandNear(DimensionId id, double x, double feet)
    {
        var row = Math.Clamp((int)Math.Floor(feet), 1, Column.Height - 1);
        var at = Land.Around((int)Math.Floor(x));
        foreach (var off in StandOffsets)
        {
            var column = Land.Around(at + off);
            if (lands.At(id, column)[row - 1].IsOpen() && lands.At(id, column)[row].IsSolid()) return new Spot(column, row - 1);
        }
        return new Spot(at, Math.Clamp(lands.GroundAt(id, at) - 1, 0, Column.Height - 1));
    }
}

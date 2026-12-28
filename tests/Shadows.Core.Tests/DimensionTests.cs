using Shadows.Core.Dimensions;

namespace Shadows.Core.Tests;

public class DimensionTests
{
    [Fact]
    public void There_are_far_more_dimensions_than_players() => Assert.Equal(281_474_976_710_656UL, DimensionId.Count);

    [Fact]
    public void A_combination_survives_being_written_down() => Any.Id.Sample(id => DimensionId.Parse(id.ToString()) == id);

    [Theory]
    [InlineData("")]
    [InlineData("7772")]
    [InlineData("7772-7987-777G")]
    [InlineData("7772-7987-77777")]
    [InlineData("+772-7987-7777")]
    [InlineData(null)]
    public void Nonsense_is_not_a_combination(string? text) => Assert.False(DimensionId.TryParse(text, out _));

    [Fact]
    public void Setting_one_dial_leaves_the_others_alone() =>
        Gen.Select(Any.Id, Any.Dial, Gen.Int[0, DimensionId.Notches - 1]).Sample((id, dial, notch) =>
        {
            var set = id.With(dial, notch);
            return Enum.GetValues<Dial>().All(d => set[d] == (d == dial ? notch : id[d]));
        });

    [Fact]
    public void Distance_in_shadow_behaves_like_distance() =>
        Gen.Select(Any.Id, Any.Id, Any.Id).Sample((a, b, c) =>
            a.ClicksTo(a) == 0 && a.ClicksTo(b) == b.ClicksTo(a) && a.ClicksTo(c) <= a.ClicksTo(b) + b.ClicksTo(c) && (a == b || a.ClicksTo(b) > 0));

    [Fact]
    public void Dials_stop_at_both_ends() =>
        Gen.Select(Any.Id, Any.Dial).Sample((id, dial) => id.Turn(dial, 99)[dial] == 15 && id.Turn(dial, -99)[dial] == 0);

    [Fact]
    public void Others_fade_click_by_click_in_every_direction_and_are_gone_after_four()
    {
        Assert.Equal(1f, Sight.Between(Any.Middle, Any.Middle));
        foreach (var dial in Enum.GetValues<Dial>())
            foreach (var way in new[] { 1, -1 })
            {
                var start = Any.Middle.With(dial, 7);
                var clarity = Enumerable.Range(0, 6).Select(n => Sight.Between(start, start.Turn(dial, n * way))).ToArray();
                for (var n = 1; n <= Sight.Reach; n++) Assert.InRange(clarity[n], 0.1f, clarity[n - 1] - 0.05f);
                Assert.Equal(0f, clarity[Sight.Reach + 1]);
            }
    }

    [Fact]
    public void Seeing_is_mutual() => Gen.Select(Any.Id, Any.Id).Sample((a, b) => Sight.Between(a, b) == Sight.Between(b, a));

    [Fact]
    public void The_rules_know_nothing_of_the_engine() =>
        Assert.All(typeof(DimensionId).Assembly.GetReferencedAssemblies(), a => Assert.StartsWith("System", a.Name!, StringComparison.Ordinal));
}

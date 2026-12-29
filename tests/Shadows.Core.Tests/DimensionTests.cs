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
    public void Dials_go_round_and_round() =>
        Gen.Select(Any.Id, Any.Dial, Gen.Int[-99, 99]).Sample((id, dial, clicks) =>
            id.Turn(dial, DimensionId.Notches) == id && id.Turn(dial, clicks).Turn(dial, -clicks) == id && id.Turn(dial, clicks)[dial] == ((id[dial] + clicks) % 16 + 16) % 16);

    [Fact]
    public void From_the_last_notch_to_the_first_is_a_click_like_any_other()
    {
        foreach (var dial in Enum.GetValues<Dial>())
        {
            Assert.Equal(1, DimensionId.Top.ClicksTo(DimensionId.Top.With(dial, 15)));
            // Further and further for eight clicks, and then back up to the top.
            Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 7, 6, 5, 4, 3, 2, 1], Enumerable.Range(0, 16).Select(n => DimensionId.Top.ClicksTo(DimensionId.Top.Turn(dial, n))));
        }
    }

    [Fact]
    public void The_town_is_at_the_top_and_the_darkness_is_as_far_from_it_as_anyone_can_go()
    {
        Assert.Equal(DimensionId.Top, Generation.Town.Dimension);
        Assert.All(Enum.GetValues<Dial>(), dial => Assert.Equal((0, 8), (DimensionId.Top[dial], DimensionId.Bottom[dial])));
        Assert.Equal(DimensionId.Furthest, DimensionId.Top.ClicksTo(DimensionId.Bottom));
        Any.Id.Sample(id =>
        {
            Assert.Equal(DimensionId.Furthest, id.ClicksTo(DimensionId.Top) + id.ClicksTo(DimensionId.Bottom));
            Assert.Equal(DimensionId.Furthest, id.ClicksTo(id.Across));
            Assert.Equal(id, id.Across.Across);
        });
    }

    [Fact]
    public void The_way_to_somewhere_is_the_short_way_round_every_dial() =>
        Gen.Select(Any.Id, Any.Id).Sample((from, to) =>
        {
            var id = from;
            foreach (var dial in Enum.GetValues<Dial>())
            {
                Assert.InRange(from.WayTo(to, dial), -7, 8);
                id = id.Turn(dial, from.WayTo(to, dial));
            }
            Assert.Equal(to, id);
            Assert.Equal(from.ClicksTo(to), Enum.GetValues<Dial>().Sum(d => Math.Abs(from.WayTo(to, d))));
        });

    [Fact]
    public void What_a_dial_changes_goes_an_even_step_with_every_click() =>
        Gen.Select(Any.Id, Any.Dial, Gen.Int[0, 15]).Sample((id, dial, peak) =>
        {
            Assert.Equal((1f, 0f), (id.With(dial, peak).Nearness(dial, peak), id.With(dial, peak).Turn(dial, 8).Nearness(dial, peak)));
            Assert.Equal(1 / 8f, Math.Abs(id.Nearness(dial, peak) - id.Turn(dial, 1).Nearness(dial, peak)));
        });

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

using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.PickupRecommendations;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.PickupRecommendations;

public sealed class PickupWindowRecommenderTests
{
    private static readonly DateTime Day = new(2026, 12, 9);

    private static PickupWindowCapacity Window(int hour, int minute, int booked, int capacity = 20)
    {
        var start = Day.AddHours(hour).AddMinutes(minute);
        return new PickupWindowCapacity(start, start.AddMinutes(15), booked, capacity, Math.Max(0, capacity - booked), booked >= capacity);
    }

    [Fact]
    public void Given_SeveralOpenWindows_When_Recommend_Then_PicksFewestBookedAndExplainsInRomanian()
    {
        var windows = new[] { Window(12, 0, 9), Window(12, 15, 3), Window(12, 30, 5) };

        var result = PickupWindowRecommender.Recommend(windows, Day.AddHours(9), Day.AddHours(9).AddMinutes(14));

        result.Recommended!.WindowStart.Should().Be(Day.AddHours(12).AddMinutes(15));
        result.Recommended.IsRecommended.Should().BeTrue();
        result.Reason.Should().Be("Cel mai liniștit: 12:15, 3 comenzi programate");
        result.Windows.Should().HaveCount(3);
        result.Windows.Count(w => w.IsRecommended).Should().Be(1);
        result.Windows.Should().OnlyContain(w => w.IsAvailable);
        result.Windows[0].LoadPercent.Should().Be(45);
    }

    [Fact]
    public void Given_TieOnBookedCount_When_Recommend_Then_EarliestWindowWins()
    {
        var windows = new[] { Window(13, 0, 2), Window(12, 45, 2) };

        var result = PickupWindowRecommender.Recommend(windows, Day.AddHours(9), Day.AddHours(9));

        result.Recommended!.WindowStart.Should().Be(Day.AddHours(12).AddMinutes(45));
    }

    [Fact]
    public void Given_PastFullAndNotReadyWindows_When_Recommend_Then_TheyAreMarkedAndSkipped()
    {
        var now = Day.AddHours(11).AddMinutes(20);
        var windows = new[]
        {
            Window(11, 15, 0),            // started before now
            Window(11, 30, 0),            // starts before the order can be ready (11:35)
            Window(11, 45, 20),           // full
            Window(12, 0, 7),
        };

        var result = PickupWindowRecommender.Recommend(windows, now, now.AddMinutes(15));

        result.Windows.Select(w => w.UnavailableReason).Should().Equal(
            PickupWindowUnavailableReason.Past,
            PickupWindowUnavailableReason.NotReadyInTime,
            PickupWindowUnavailableReason.Full,
            null);
        result.Recommended!.WindowStart.Should().Be(Day.AddHours(12));
        result.Reason.Should().Be("Cel mai liniștit: 12:00, 7 comenzi programate");
    }

    [Fact]
    public void Given_OnlyFullFutureWindows_When_Recommend_Then_NoRecommendationWithFullReason()
    {
        var windows = new[] { Window(12, 0, 20), Window(12, 15, 25) };

        var result = PickupWindowRecommender.Recommend(windows, Day.AddHours(9), Day.AddHours(9));

        result.Recommended.Should().BeNull();
        result.Reason.Should().Be("Toate intervalele în care comanda poate fi gata sunt pline.");
        result.Windows[1].LoadPercent.Should().Be(100);
    }

    [Fact]
    public void Given_AllWindowsPast_When_Recommend_Then_NoRecommendationWithDayOverReason()
    {
        var windows = new[] { Window(11, 0, 1) };

        var result = PickupWindowRecommender.Recommend(windows, Day.AddHours(16), Day.AddHours(16));

        result.Recommended.Should().BeNull();
        result.Reason.Should().Be("Nu mai sunt intervale de ridicare în această zi.");
    }

    [Fact]
    public void Given_NoWindows_When_Recommend_Then_NoRecommendation()
    {
        var result = PickupWindowRecommender.Recommend([], Day, Day);

        result.Windows.Should().BeEmpty();
        result.Recommended.Should().BeNull();
    }

    [Fact]
    public void Given_ZeroCapacity_When_Recommend_Then_LoadIsFull()
    {
        var result = PickupWindowRecommender.Recommend([Window(12, 0, 0, capacity: 0)], Day, Day);

        result.Windows.Single().LoadPercent.Should().Be(100);
    }

    [Fact]
    public void Given_NullCapacities_When_Recommend_Then_Throws()
    {
        var act = () => PickupWindowRecommender.Recommend(null!, Day, Day);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0, "nicio comandă programată")]
    [InlineData(1, "o comandă programată")]
    [InlineData(2, "2 comenzi programate")]
    [InlineData(19, "19 comenzi programate")]
    [InlineData(20, "20 de comenzi programate")]
    [InlineData(101, "101 comenzi programate")]
    public void Given_Count_When_DescribeScheduledOrders_Then_UsesRomanianGrammar(int count, string expected)
    {
        PickupWindowRecommender.DescribeScheduledOrders(count).Should().Be(expected);
    }
}

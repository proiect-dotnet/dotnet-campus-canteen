using dotnet_campus_canteen.Domain.Feedback;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Feedback;

public sealed class MenuItemRatingInsightsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid DishA = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid DishB = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private static DishRating ARating(Guid dish, int score, double daysAgo = 1, string? comment = null) =>
        new(dish, score, Now.AddDays(-daysAgo), comment);

    private static FeedbackInsightsSettings Settings(int minRatings = 1, double priorWeight = 5) =>
        new() { MinRatings = minRatings, PriorWeight = priorWeight };

    // ---- Attribution ----

    [Fact]
    public void Given_FeedbackOnAMultiDishOrder_When_Attributing_Then_EveryDishGetsTheScoreOnceWhateverItsQuantity()
    {
        // Arrange: 3 portions of A and 1 of B in the same order.
        var order = RatingTestData.APickedUpOrderWithQuantities(Guid.NewGuid(), (DishA, 3), (DishB, 1));
        var feedback = RatingTestData.AFeedback(order, 2, Now, "rece");

        // Act
        var ratings = MenuItemRatingInsights.Attribute([order], [feedback]);

        // Assert
        ratings.Should().HaveCount(2);
        ratings.Select(r => r.MenuItemId).Should().BeEquivalentTo([DishA, DishB]);
        ratings.Should().OnlyContain(r => r.Score == 2 && r.Comment == "rece" && r.CreatedAt == Now);
    }

    [Fact]
    public void Given_FeedbackWhoseOrderIsMissingOrNotPickedUp_When_Attributing_Then_ItIsIgnored()
    {
        // Arrange
        var pickedUp = RatingTestData.APickedUpOrder(Guid.NewGuid(), DishA);
        var feedback = RatingTestData.AFeedback(pickedUp, 4, Now);
        var start = new DateTime(2026, 12, 10, 12, 0, 0);
        var placed = Order.Create(
            pickedUp.Id,
            pickedUp.StudentId,
            PickupWindow.Create(start, start.AddMinutes(15)).Value,
            [OrderLine.Create(Guid.NewGuid(), DishA, 1, new Price(10m, Currency.RON)).Value]).Value;

        // Act
        var withoutOrder = MenuItemRatingInsights.Attribute([], [feedback]);
        var withPlacedOrder = MenuItemRatingInsights.Attribute([placed], [feedback]);

        // Assert
        withoutOrder.Should().BeEmpty();
        withPlacedOrder.Should().BeEmpty();
    }

    // ---- Smoothing and minimum number of ratings ----

    [Fact]
    public void Given_OneFiveStarRating_When_Smoothing_Then_StaysCloseToThePrior()
    {
        // Act
        var smoothed = MenuItemRatingInsights.Smooth(sum: 5, count: 1, FeedbackInsightsSettings.Default);

        // Assert: (5 * 3.5 + 5) / (5 + 1) = 3.75
        smoothed.Should().BeApproximately(3.75, 1e-9);
    }

    [Fact]
    public void Given_ManyRatings_When_Smoothing_Then_ApproachesTheirAverage()
    {
        // Act
        var smoothed = MenuItemRatingInsights.Smooth(sum: 2 * 95, count: 95, FeedbackInsightsSettings.Default);

        // Assert: (17.5 + 190) / 100 = 2.075
        smoothed.Should().BeApproximately(2.075, 1e-9);
    }

    [Fact]
    public void Given_NoPriorWeight_When_Smoothing_Then_ReturnsThePlainAverageOrThePriorWithoutRatings()
    {
        // Arrange
        var settings = Settings(priorWeight: 0);

        // Act / Assert
        MenuItemRatingInsights.Smooth(9, 3, settings).Should().BeApproximately(3, 1e-9);
        MenuItemRatingInsights.Smooth(0, 0, settings).Should().Be(settings.PriorMean);
    }

    [Fact]
    public void Given_FewerRatingsThanTheMinimum_When_Calculating_Then_HasNoScoreButKeepsCountAndDistribution()
    {
        // Arrange
        var ratings = new[] { ARating(DishA, 1), ARating(DishA, 1), ARating(DishA, 5) };

        // Act
        var insight = MenuItemRatingInsights.Calculate(ratings, Settings(minRatings: 4), Now)[DishA];

        // Assert
        insight.EnoughRatings.Should().BeFalse();
        insight.SmoothedRating.Should().BeNull();
        insight.RatingCount.Should().Be(3);
        insight.Distribution.Should().Equal(2, 0, 0, 0, 1);
    }

    [Fact]
    public void Given_ExactlyTheMinimumNumberOfRatings_When_Calculating_Then_HasASmoothedScore()
    {
        // Arrange
        var ratings = Enumerable.Range(0, 5).Select(_ => ARating(DishA, 1)).ToList();

        // Act
        var insight = MenuItemRatingInsights.Calculate(ratings, FeedbackInsightsSettings.Default, Now)[DishA];

        // Assert: (17.5 + 5) / 10 = 2.25
        insight.EnoughRatings.Should().BeTrue();
        insight.SmoothedRating.Should().Be(2.25);
    }

    [Fact]
    public void Given_RatingsOfTwoDishes_When_Calculating_Then_EachDishHasItsOwnInsight()
    {
        // Arrange
        var ratings = new[] { ARating(DishA, 5), ARating(DishB, 1) };

        // Act
        var insights = MenuItemRatingInsights.Calculate(ratings, Settings(), Now);

        // Assert
        insights.Should().HaveCount(2);
        insights[DishA].SmoothedRating.Should().BeGreaterThan(insights[DishB].SmoothedRating!.Value);
    }

    // ---- Comments ----

    [Fact]
    public void Given_Comments_When_Calculating_Then_ReturnsTheNewestNonEmptyOnesUpToTheLimit()
    {
        // Arrange
        var ratings = new[]
        {
            ARating(DishA, 4, daysAgo: 3, comment: "vechi"),
            ARating(DishA, 2, daysAgo: 1, comment: "nou"),
            ARating(DishA, 3, daysAgo: 2, comment: "mijloc"),
            ARating(DishA, 5, daysAgo: 0.5, comment: "   "),
            ARating(DishA, 5, daysAgo: 0.2),
        };

        // Act
        var insight = MenuItemRatingInsights.Calculate(ratings, Settings() with { CommentsPerItem = 2 }, Now)[DishA];

        // Assert
        insight.RecentComments.Select(c => (c.Comment, c.Score)).Should().Equal(("nou", 2), ("mijloc", 3));
    }

    [Fact]
    public void Given_AComment_When_Calculating_Then_TheCommentCarriesNoStudentInformation()
    {
        // Assert: the type itself cannot hold who wrote the comment.
        typeof(AnonymousComment).GetProperties().Select(p => p.Name)
            .Should().BeEquivalentTo(["Score", "Comment", "CreatedAt"]);
    }

    [Fact]
    public void Given_CommentWithHtml_When_Calculating_Then_ItIsKeptAsPlainText()
    {
        // Arrange
        var ratings = new[] { ARating(DishA, 1, comment: "<script>alert(1)</script>") };

        // Act
        var insight = MenuItemRatingInsights.Calculate(ratings, Settings(), Now)[DishA];

        // Assert: stored and returned verbatim; JSON and React escape it when displayed.
        insight.RecentComments.Single().Comment.Should().Be("<script>alert(1)</script>");
    }

    // ---- Trend ----

    [Fact]
    public void Given_HigherScoresInTheLastWindow_When_Calculating_Then_TrendIsUp()
    {
        // Arrange: 3 recent fives, 3 older twos (14-day windows).
        var ratings = new[]
        {
            ARating(DishA, 5, 1), ARating(DishA, 5, 2), ARating(DishA, 5, 3),
            ARating(DishA, 2, 15), ARating(DishA, 2, 20), ARating(DishA, 2, 27),
        };

        // Act
        var trend = MenuItemRatingInsights.Calculate(ratings, Settings(), Now)[DishA].Trend;

        // Assert
        trend.Should().Be(new RatingTrend(5, 3, 2, 3, RatingTrendDirection.Up));
    }

    [Fact]
    public void Given_LowerScoresInTheLastWindow_When_Calculating_Then_TrendIsDown()
    {
        // Arrange
        var ratings = new[]
        {
            ARating(DishA, 2, 1), ARating(DishA, 2, 2), ARating(DishA, 3, 3),
            ARating(DishA, 5, 15), ARating(DishA, 4, 20), ARating(DishA, 5, 27),
        };

        // Act
        var trend = MenuItemRatingInsights.Calculate(ratings, Settings(), Now)[DishA].Trend;

        // Assert
        trend!.Direction.Should().Be(RatingTrendDirection.Down);
        trend.RecentAverage.Should().Be(2.33);
        trend.PreviousAverage.Should().Be(4.67);
    }

    [Theory]
    [InlineData(0.2, RatingTrendDirection.Stable)]
    [InlineData(0.3, RatingTrendDirection.Up)]
    public void Given_ASmallChange_When_Calculating_Then_ItIsStableBelowTheMinimumDelta(double delta, RatingTrendDirection expected)
    {
        // Arrange: averages 3 + delta vs 3, both computed from 10 ratings per window.
        var recent = Enumerable.Range(0, 10).Select(i => ARating(DishA, i < delta * 10 ? 4 : 3, 1));
        var previous = Enumerable.Range(0, 10).Select(_ => ARating(DishA, 3, 20));

        // Act
        var trend = MenuItemRatingInsights.Calculate(recent.Concat(previous), Settings(), Now)[DishA].Trend;

        // Assert
        trend!.Direction.Should().Be(expected);
    }

    [Fact]
    public void Given_TooFewRatingsInOneWindow_When_Calculating_Then_HasNoTrend()
    {
        // Arrange: 3 recent, only 2 in the previous window (minimum 3).
        var ratings = new[]
        {
            ARating(DishA, 5, 1), ARating(DishA, 5, 2), ARating(DishA, 5, 3),
            ARating(DishA, 1, 15), ARating(DishA, 1, 20),
        };

        // Act
        var trend = MenuItemRatingInsights.Calculate(ratings, Settings(), Now)[DishA].Trend;

        // Assert
        trend.Should().BeNull();
    }

    [Fact]
    public void Given_RatingsOnTheWindowBorders_When_Calculating_Then_EachBorderBelongsToTheOlderWindowAndOlderRatingsAreIgnored()
    {
        // Arrange: exactly 14 days ago -> previous window; exactly 28 days ago -> outside both; future -> ignored.
        var ratings = new[]
        {
            ARating(DishA, 5, 0), ARating(DishA, 5, 1), ARating(DishA, 5, 2),
            ARating(DishA, 1, 14), ARating(DishA, 1, 20), ARating(DishA, 1, 27.9),
            ARating(DishA, 5, 28), ARating(DishA, 5, -1),
        };

        // Act
        var trend = MenuItemRatingInsights.Calculate(ratings, Settings(), Now)[DishA].Trend;

        // Assert
        trend.Should().Be(new RatingTrend(5, 3, 1, 3, RatingTrendDirection.Up));
    }

    // ---- Settings ----

    [Fact]
    public void Given_OutOfRangeSettings_When_Normalizing_Then_EveryValueFallsBackToItsDefault()
    {
        // Arrange
        var invalid = new FeedbackInsightsSettings
        {
            MinRatings = 0, PriorMean = 6, PriorWeight = -1, TrendWindowDays = 0, TrendMinRatings = 0,
            TrendMinDelta = 5, SuggestionWeight = 2, CommentsPerItem = 11,
        };

        // Act
        var normalized = invalid.Normalize();

        // Assert
        normalized.Should().Be(FeedbackInsightsSettings.Default);
    }

    [Fact]
    public void Given_ValidSettings_When_Normalizing_Then_TheyAreKept()
    {
        // Arrange
        var valid = new FeedbackInsightsSettings
        {
            MinRatings = 1, PriorMean = 5, PriorWeight = 0, TrendWindowDays = 90, TrendMinRatings = 100,
            TrendMinDelta = 0, SuggestionWeight = 1, CommentsPerItem = 0,
        };

        // Act / Assert
        valid.Normalize().Should().Be(valid);
    }
}

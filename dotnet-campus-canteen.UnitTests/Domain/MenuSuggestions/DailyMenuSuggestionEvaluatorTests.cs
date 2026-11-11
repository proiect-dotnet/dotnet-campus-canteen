using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Domain.MenuSuggestions;

public sealed class DailyMenuSuggestionEvaluatorTests
{
    private static readonly DateOnly LastDay = new(2026, 10, 31);

    private static MenuItemSalesHistory AHistory(int number, params int[] series) =>
        new(Guid.Parse($"00000000-0000-0000-0000-{number:D12}"),
            series.Select((portions, i) => new DailyOrderCount(LastDay.AddDays(i - series.Length + 1), portions)).ToList());

    // 21 training days, then 14 held-out days.
    private static int[] Series(int[] train, int heldOut) => [.. train, .. Enumerable.Repeat(heldOut, 14)];

    [Fact]
    public void Given_NoHistories_When_Evaluating_Then_ReturnsNull()
    {
        // Act
        var evaluation = DailyMenuSuggestionEvaluator.Evaluate(new LastValueDemandForecaster(), [], 5);

        // Assert
        evaluation.Should().BeNull();
    }

    [Fact]
    public void Given_HistoryNotLongerThanTheHoldoutPlusOneWeek_When_Evaluating_Then_ReturnsNull()
    {
        // Arrange
        var histories = new[] { AHistory(1, Enumerable.Repeat(10, 21).ToArray()) };

        // Act
        var evaluation = DailyMenuSuggestionEvaluator.Evaluate(new LastValueDemandForecaster(), histories, 1);

        // Assert
        evaluation.Should().BeNull();
    }

    [Fact]
    public void Given_ItemsWithAStableRanking_When_Evaluating_Then_EveryRankingFindsTheRealTopSellersAndNoneWins()
    {
        // Arrange
        var histories = new[]
        {
            AHistory(1, Enumerable.Repeat(10, 35).ToArray()),
            AHistory(2, Enumerable.Repeat(5, 35).ToArray()),
            AHistory(3, Enumerable.Repeat(1, 35).ToArray())
        };

        // Act
        var evaluation = DailyMenuSuggestionEvaluator.Evaluate(new LastValueDemandForecaster(), histories, 1);

        // Assert
        evaluation.Should().Be(new DailyMenuSuggestionEvaluation(14, 1, 1.0, 1.0, 1.0));
        evaluation!.BeatsBaselines.Should().BeFalse();
    }

    [Fact]
    public void Given_ARankingThatChangesAtTheEndOfTraining_When_Evaluating_Then_OnlyTheModelThatFollowsItWins()
    {
        // Arrange
        // Item 1 sold most for 20 days, then dropped; item 2 rose on the last training day and stays the best seller.
        var histories = new[]
        {
            AHistory(1, Series([.. Enumerable.Repeat(10, 20), 0], 4)),
            AHistory(2, Series([.. Enumerable.Repeat(5, 20), 6], 8))
        };

        // Act
        var evaluation = DailyMenuSuggestionEvaluator.Evaluate(new LastValueDemandForecaster(), histories, 1);

        // Assert
        // Same weekday last week picks item 2 only on the weekday of the last training day: 2 of the 14 held-out days.
        evaluation.Should().Be(new DailyMenuSuggestionEvaluation(14, 1, 1.0, 2.0 / 14, 0.0));
        evaluation!.BeatsBaselines.Should().BeTrue();
    }

    [Fact]
    public void Given_TooLittleHistoryForTheModel_When_Evaluating_Then_TheModelFallsBackToTheBaselineForecast()
    {
        // Arrange
        var forecaster = new LastValueDemandForecaster { MinHistoryDays = 100 };
        var histories = new[]
        {
            AHistory(1, Series([.. Enumerable.Repeat(10, 20), 0], 4)),
            AHistory(2, Series([.. Enumerable.Repeat(5, 20), 6], 8))
        };

        // Act
        var evaluation = DailyMenuSuggestionEvaluator.Evaluate(forecaster, histories, 1);

        // Assert
        evaluation!.ModelOverlap.Should().Be(evaluation.SameWeekdayOverlap);
        evaluation.BeatsBaselines.Should().BeFalse();
    }

    [Fact]
    public void Given_SizeLargerThanTheMenu_When_Evaluating_Then_UsesTheWholeMenu()
    {
        // Arrange
        var histories = new[] { AHistory(1, Enumerable.Repeat(10, 35).ToArray()), AHistory(2, Enumerable.Repeat(5, 35).ToArray()) };

        // Act
        var evaluation = DailyMenuSuggestionEvaluator.Evaluate(new LastValueDemandForecaster(), histories, 5);

        // Assert
        evaluation!.Size.Should().Be(2);
        evaluation.ModelOverlap.Should().Be(1.0);
    }
}

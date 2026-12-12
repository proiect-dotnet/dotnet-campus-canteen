using FluentAssertions;
using dotnet_campus_canteen.Domain.MenuSuggestions;

namespace dotnet_campus_canteen.Tests.Domain.MenuSuggestions;

public sealed class DailyMenuSuggestionLimitsTests
{
    private static readonly DateOnly Today = new(2026, 11, 11);

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(20)]
    public void Given_SizeWithinLimits_When_Validating_Then_Succeeds(int size)
    {
        // Act
        var result = DailyMenuSuggestionLimits.ValidateSize(size);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public void Given_SizeOutsideLimits_When_Validating_Then_ReturnsInvalidSuggestionSize(int size)
    {
        // Act
        var result = DailyMenuSuggestionLimits.ValidateSize(size);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidSuggestionSize");
        result.Error.Message.Should().Contain("between 1 and 20");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(14)]
    public void Given_DateFromTomorrowToTheForecastHorizon_When_Validating_Then_Succeeds(int daysAhead)
    {
        // Act
        var result = DailyMenuSuggestionLimits.ValidateDate(Today.AddDays(daysAhead), Today);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(15)]
    public void Given_DateOutsideTheForecastRange_When_Validating_Then_ReturnsInvalidSuggestionDate(int daysAhead)
    {
        // Act
        var result = DailyMenuSuggestionLimits.ValidateDate(Today.AddDays(daysAhead), Today);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidSuggestionDate");
        result.Error.Message.Should().Contain("between 2026-11-12 and 2026-11-25");
    }
}

using dotnet_campus_canteen.Domain.Feedback;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.MenuSuggestions;

public sealed class DailyMenuSelectorRatingTests
{
    private static MenuItemCandidate ACandidate(int number, string name, int portions, double minutes, params Ingredient[] ingredients) =>
        new(MenuItem.Create(Guid.Parse($"00000000-0000-0000-0000-{number:D12}"), new Price(5m, Currency.EUR), name, ingredients: ingredients).Value, portions, minutes);

    private static Guid Id(int number) => Guid.Parse($"00000000-0000-0000-0000-{number:D12}");

    private static Dictionary<Ingredient, int> PlentyOfStock() => Enum.GetValues<Ingredient>().ToDictionary(i => i, _ => 1000);

    private static MenuItemRatingInsight AnInsight(int number, double? smoothed, bool enough) =>
        new(Id(number), enough ? 10 : 2, smoothed, enough, [0, 0, 0, 0, 0], null, []);

    // Scenarios that exercise every existing rule: demand order, ties, stock skip, yesterday's menu, quick/slow swap.
    public static TheoryData<string> Scenarios => new() { "demand", "ties", "stock", "variety", "quick" };

    private static (MenuItemCandidate[] Candidates, Dictionary<Ingredient, int> Stock, Guid[] Previous, int Size) Scenario(string name) =>
        name switch
        {
            "demand" => ([ACandidate(1, "Soup", 30, 5, Ingredient.Tomato), ACandidate(2, "Fries", 50, 5, Ingredient.Potato), ACandidate(3, "Salad", 10, 5, Ingredient.Lettuce), ACandidate(4, "Rice Bowl", 40, 5, Ingredient.Rice)], PlentyOfStock(), [], 3),
            "ties" => ([ACandidate(3, "B", 20, 5, Ingredient.Rice), ACandidate(1, "A", 20, 5, Ingredient.Rice), ACandidate(2, "A", 20, 5, Ingredient.Rice)], PlentyOfStock(), [], 2),
            "stock" => ([ACandidate(1, "Burger", 50, 5, Ingredient.BeefPatty, Ingredient.Bun), ACandidate(2, "Fries", 40, 5, Ingredient.Potato)], new Dictionary<Ingredient, int> { [Ingredient.BeefPatty] = 10, [Ingredient.Bun] = 100, [Ingredient.Potato] = 100 }, [], 2),
            "variety" => ([ACandidate(1, "Soup", 50, 5, Ingredient.Tomato), ACandidate(2, "Fries", 40, 5, Ingredient.Potato), ACandidate(3, "Salad", 30, 5, Ingredient.Lettuce)], PlentyOfStock(), [Id(1)], 2),
            _ => ([ACandidate(1, "Stew", 50, 30, Ingredient.Potato), ACandidate(2, "Roast", 40, 25, Ingredient.Chicken), ACandidate(3, "Sandwich", 10, 3, Ingredient.Bread), ACandidate(4, "Toast", 5, 2, Ingredient.Bread)], PlentyOfStock(), [], 2),
        };

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void Given_NoRatings_When_Selecting_Then_TheResultIsIdenticalToTheSuggestionWithoutRatings(string scenario)
    {
        // Arrange
        var (candidates, stock, previous, size) = Scenario(scenario);
        var before = DailyMenuSelector.Select(candidates, stock, previous, size);

        // Act
        var withNull = DailyMenuSelector.Select(candidates, stock, previous, size, null);
        var withEmpty = DailyMenuSelector.Select(candidates, stock, previous, size, new Dictionary<Guid, MenuItemRatingAdjustment>());

        // Assert: same items, same order, same portions, same reasons.
        withNull.Should().Equal(before);
        withEmpty.Should().Equal(before);
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void Given_RatingsBelowTheMinimum_When_Selecting_Then_TheResultIsIdenticalToTheSuggestionWithoutRatings(string scenario)
    {
        // Arrange: every dish rated 1.0 but with too few ratings -> no adjustment at all.
        var (candidates, stock, previous, size) = Scenario(scenario);
        var insights = candidates.ToDictionary(c => c.MenuItem.Id, c => AnInsight(0, null, false) with { MenuItemId = c.MenuItem.Id });
        var adjustments = MenuItemRatingAdjustment.FromInsights(insights, FeedbackInsightsSettings.Default);

        // Act
        var result = DailyMenuSelector.Select(candidates, stock, previous, size, adjustments);

        // Assert
        adjustments.Should().BeEmpty();
        result.Should().Equal(DailyMenuSelector.Select(candidates, stock, previous, size));
    }

    [Fact]
    public void Given_ALowRatingAboveTheMinimum_When_Selecting_Then_TheDishMovesDownAndTheReasonSaysSo()
    {
        // Arrange: close demand (50 vs 48); Soup rated 1.0 -> factor 0.875 -> 43.75 < 48.
        var candidates = new[] { ACandidate(1, "Soup", 50, 5, Ingredient.Tomato), ACandidate(2, "Fries", 48, 5, Ingredient.Potato) };
        var adjustments = MenuItemRatingAdjustment.FromInsights(
            new Dictionary<Guid, MenuItemRatingInsight> { [Id(1)] = AnInsight(1, 1.0, true) },
            FeedbackInsightsSettings.Default);

        // Act
        var result = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 2, adjustments);

        // Assert
        result.Select(r => r.Name).Should().Equal("Fries", "Soup");
        result[1].Reason.Should().EndWith("student rating 1.0/5, moved down");
        result[1].Reason.Should().StartWith(DailyMenuSelector.HighDemand);
        result[0].Reason.Should().NotContain("student rating");
    }

    [Fact]
    public void Given_TheSameLowRatingBelowTheMinimum_When_Selecting_Then_TheDishKeepsItsPlace()
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Soup", 50, 5, Ingredient.Tomato), ACandidate(2, "Fries", 48, 5, Ingredient.Potato) };
        var adjustments = MenuItemRatingAdjustment.FromInsights(
            new Dictionary<Guid, MenuItemRatingInsight> { [Id(1)] = AnInsight(1, null, false) },
            FeedbackInsightsSettings.Default);

        // Act
        var result = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 2, adjustments);

        // Assert
        result.Select(r => r.Name).Should().Equal("Soup", "Fries");
        result.Should().OnlyContain(r => !r.Reason.Contains("student rating"));
    }

    [Fact]
    public void Given_AHighRating_When_Selecting_Then_TheDishMovesUpIntoTheMenu()
    {
        // Arrange: size 1; Fries 47 * 1.075 (rating 5) = 50.5 > 50.
        var candidates = new[] { ACandidate(1, "Soup", 50, 5, Ingredient.Tomato), ACandidate(2, "Fries", 47, 5, Ingredient.Potato) };
        var adjustments = new Dictionary<Guid, MenuItemRatingAdjustment> { [Id(2)] = MenuItemRatingAdjustment.From(5.0, FeedbackInsightsSettings.Default) };

        // Act
        var result = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 1, adjustments);

        // Assert
        result.Should().ContainSingle().Which.Reason.Should().EndWith("student rating 5.0/5, moved up");
    }

    [Fact]
    public void Given_ARatingThatDoesNotChangeThePlace_When_Selecting_Then_TheReasonDoesNotMentionIt()
    {
        // Arrange: demand far apart, the rating cannot reorder.
        var candidates = new[] { ACandidate(1, "Soup", 100, 5, Ingredient.Tomato), ACandidate(2, "Fries", 10, 5, Ingredient.Potato) };
        var adjustments = new Dictionary<Guid, MenuItemRatingAdjustment> { [Id(1)] = MenuItemRatingAdjustment.From(1.0, FeedbackInsightsSettings.Default) };

        // Act
        var result = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 2, adjustments);

        // Assert
        result.Select(r => r.Name).Should().Equal("Soup", "Fries");
        result.Should().OnlyContain(r => !r.Reason.Contains("student rating"));
    }

    [Theory]
    [InlineData(1.0, 0.875)]
    [InlineData(3.5, 1.0)]
    [InlineData(5.0, 1.075)]
    public void Given_ARating_When_BuildingTheAdjustment_Then_TheFactorIsSmallAndCenteredOnThePrior(double rating, double factor)
    {
        // Act
        var adjustment = MenuItemRatingAdjustment.From(rating, FeedbackInsightsSettings.Default);

        // Assert
        adjustment.Factor.Should().BeApproximately(factor, 1e-9);
    }

    [Fact]
    public void Given_SuggestionWeightZero_When_BuildingAdjustments_Then_NoDishIsAdjusted()
    {
        // Arrange
        var insights = new Dictionary<Guid, MenuItemRatingInsight> { [Id(1)] = AnInsight(1, 1.0, true) };

        // Act
        var adjustments = MenuItemRatingAdjustment.FromInsights(insights, FeedbackInsightsSettings.Default with { SuggestionWeight = 0 });

        // Assert
        adjustments.Should().BeEmpty();
    }
}

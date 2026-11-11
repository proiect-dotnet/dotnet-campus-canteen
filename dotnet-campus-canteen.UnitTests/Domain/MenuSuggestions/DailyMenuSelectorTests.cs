using FluentAssertions;
using dotnet_campus_canteen.Domain.MenuSuggestions;

namespace dotnet_campus_canteen.Tests.Domain.MenuSuggestions;

public sealed class DailyMenuSelectorTests
{
    private static MenuItemCandidate ACandidate(int number, string name, int portions, double minutes, params Ingredient[] ingredients) =>
        new(MenuItem.Create(Guid.Parse($"00000000-0000-0000-0000-{number:D12}"), new Price(5m, Currency.EUR), name, ingredients: ingredients).Value, portions, minutes);

    private static Dictionary<Ingredient, int> PlentyOfStock() => Enum.GetValues<Ingredient>().ToDictionary(i => i, _ => 1000);

    [Fact]
    public void Given_MoreCandidatesThanSize_When_Selecting_Then_ReturnsTheItemsWithTheMostPredictedPortions()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Soup", 30, 5, Ingredient.Tomato),
            ACandidate(2, "Fries", 50, 5, Ingredient.Potato),
            ACandidate(3, "Salad", 10, 5, Ingredient.Lettuce),
            ACandidate(4, "Rice Bowl", 40, 5, Ingredient.Rice)
        };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 2);

        // Assert
        selected.Select(s => (s.Name, s.PredictedPortions)).Should().Equal(("Fries", 50), ("Rice Bowl", 40));
    }

    [Fact]
    public void Given_SizeLargerThanTheMenu_When_Selecting_Then_ReturnsEveryItemThatFits()
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Soup", 30, 5, Ingredient.Tomato), ACandidate(2, "Fries", 50, 5, Ingredient.Potato) };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 10);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Fries", "Soup");
    }

    [Fact]
    public void Given_NoCandidates_When_Selecting_Then_ReturnsAnEmptyList()
    {
        // Arrange
        var candidates = Array.Empty<MenuItemCandidate>();

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 5);

        // Assert
        selected.Should().BeEmpty();
    }

    [Fact]
    public void Given_StockBelowThePredictedPortions_When_Selecting_Then_ExcludesThatItem()
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Burger", 50, 5, Ingredient.Bun, Ingredient.BeefPatty), ACandidate(2, "Salad", 10, 5, Ingredient.Lettuce) };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.Bun] = 100, [Ingredient.BeefPatty] = 49, [Ingredient.Lettuce] = 100 };

        // Act
        var selected = DailyMenuSelector.Select(candidates, stock, [], 2);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Salad");
    }

    [Fact]
    public void Given_IngredientUsedTwicePerPortion_When_StockCoversOnlyOneUsePerPortion_Then_ExcludesThatItem()
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Double Burger", 10, 5, Ingredient.BeefPatty, Ingredient.BeefPatty) };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.BeefPatty] = 19 };

        // Act
        var selected = DailyMenuSelector.Select(candidates, stock, [], 1);

        // Assert
        selected.Should().BeEmpty();
    }

    [Fact]
    public void Given_TwoItemsSharingAnIngredient_When_TheStockCoversOnlyOne_Then_KeepsTheHigherDemandItem()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Chicken Burger", 30, 5, Ingredient.Chicken),
            ACandidate(2, "Chicken Wrap", 20, 5, Ingredient.Chicken),
            ACandidate(3, "Salad", 5, 5, Ingredient.Lettuce)
        };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.Chicken] = 40, [Ingredient.Lettuce] = 100 };

        // Act
        var selected = DailyMenuSelector.Select(candidates, stock, [], 3);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Chicken Burger", "Salad");
    }

    [Fact]
    public void Given_Stock_When_Selecting_Then_LeavesTheGivenStockUnchanged()
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Fries", 50, 5, Ingredient.Potato) };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.Potato] = 80 };

        // Act
        DailyMenuSelector.Select(candidates, stock, [], 1);

        // Assert
        stock.Should().Equal(new Dictionary<Ingredient, int> { [Ingredient.Potato] = 80 });
    }

    [Fact]
    public void Given_ItemOnYesterdaysMenu_When_OtherItemsFit_Then_SuggestsTheOtherItems()
    {
        // Arrange
        var fries = ACandidate(1, "Fries", 50, 5, Ingredient.Potato);
        var candidates = new[] { fries, ACandidate(2, "Soup", 30, 5, Ingredient.Tomato), ACandidate(3, "Salad", 10, 5, Ingredient.Lettuce) };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [fries.MenuItem.Id], 2);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Soup", "Salad");
        selected[0].Reason.Should().Contain(DailyMenuSelector.NotOnYesterdaysMenu);
    }

    [Fact]
    public void Given_NotEnoughOtherItems_When_Selecting_Then_FillsWithYesterdaysItemsAndSaysSo()
    {
        // Arrange
        var fries = ACandidate(1, "Fries", 50, 5, Ingredient.Potato);
        var candidates = new[] { fries, ACandidate(2, "Soup", 30, 5, Ingredient.Tomato) };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [fries.MenuItem.Id], 2);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Soup", "Fries");
        selected[1].Reason.Should().Contain(DailyMenuSelector.RepeatedFromYesterday);
    }

    [Fact]
    public void Given_EverySelectedItemIsSlow_When_AQuickItemFits_Then_SwapsTheLastOneForTheBestQuickItem()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Roast", 50, 12, Ingredient.Chicken),
            ACandidate(2, "Stew", 40, 11, Ingredient.BeefPatty),
            ACandidate(3, "Fries", 30, 3, Ingredient.Potato),
            ACandidate(4, "Salad", 20, 2, Ingredient.Lettuce)
        };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 2);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Roast", "Fries");
        selected[1].Reason.Should().Contain(DailyMenuSelector.QuickToPrepare);
    }

    [Fact]
    public void Given_EveryItemTakesTheSameTime_When_Selecting_Then_KeepsTheDemandOrder()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Roast", 50, 8, Ingredient.Chicken),
            ACandidate(2, "Stew", 40, 8, Ingredient.BeefPatty),
            ACandidate(3, "Fries", 30, 8, Ingredient.Potato)
        };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 2);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Roast", "Stew");
        selected.Should().NotContain(s => s.Reason.Contains(DailyMenuSelector.QuickToPrepare));
    }

    [Fact]
    public void Given_SlowItemsAndNoQuickItemThatFits_When_Selecting_Then_KeepsTheSlowItems()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Roast", 50, 12, Ingredient.Chicken),
            ACandidate(2, "Stew", 40, 11, Ingredient.BeefPatty),
            ACandidate(3, "Fries", 30, 3, Ingredient.Potato),
            ACandidate(4, "Salad", 20, 2, Ingredient.Lettuce)
        };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.Chicken] = 100, [Ingredient.BeefPatty] = 100, [Ingredient.Potato] = 0, [Ingredient.Lettuce] = 0 };

        // Act
        var selected = DailyMenuSelector.Select(candidates, stock, [], 2);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Roast", "Stew");
    }

    [Fact]
    public void Given_EqualPredictedPortions_When_Selecting_Then_BreaksTheTieByName()
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Zucchini Soup", 10, 5, Ingredient.Tomato), ACandidate(2, "Apple Salad", 10, 5, Ingredient.Lettuce) };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 1);

        // Assert
        selected.Select(s => s.Name).Should().Equal("Apple Salad");
    }

    [Fact]
    public void Given_SameInput_When_SelectingTwice_Then_ReturnsTheSameSuggestion()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Roast", 50, 12, Ingredient.Chicken),
            ACandidate(2, "Stew", 40, 11, Ingredient.BeefPatty),
            ACandidate(3, "Fries", 30, 3, Ingredient.Potato)
        };
        var first = DailyMenuSelector.Select(candidates, PlentyOfStock(), [candidates[1].MenuItem.Id], 2);

        // Act
        var second = DailyMenuSelector.Select(candidates, PlentyOfStock(), [candidates[1].MenuItem.Id], 2);

        // Assert
        second.Should().Equal(first);
    }

    [Fact]
    public void Given_ThreeItems_When_SelectingAll_Then_ReasonsSayHighModerateAndLowDemand()
    {
        // Arrange
        var candidates = new[]
        {
            ACandidate(1, "Fries", 50, 5, Ingredient.Potato),
            ACandidate(2, "Soup", 30, 5, Ingredient.Tomato),
            ACandidate(3, "Salad", 10, 5, Ingredient.Lettuce)
        };

        // Act
        var selected = DailyMenuSelector.Select(candidates, PlentyOfStock(), [], 3);

        // Assert
        selected.Select(s => s.Reason).Should().Equal(
            $"{DailyMenuSelector.HighDemand}, {DailyMenuSelector.PlentyOfIngredients}",
            $"{DailyMenuSelector.ModerateDemand}, {DailyMenuSelector.PlentyOfIngredients}",
            $"{DailyMenuSelector.LowDemand}, {DailyMenuSelector.PlentyOfIngredients}");
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(19, false)]
    public void Given_StockComparedWithTwiceTheNeed_When_Selecting_Then_ReasonMentionsPlentyOnlyFromTwiceTheNeed(int potatoes, bool plenty)
    {
        // Arrange
        var candidates = new[] { ACandidate(1, "Fries", 10, 5, Ingredient.Potato) };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.Potato] = potatoes };

        // Act
        var selected = DailyMenuSelector.Select(candidates, stock, [], 1);

        // Assert
        selected.Single().Reason.Contains(DailyMenuSelector.PlentyOfIngredients).Should().Be(plenty);
    }
}

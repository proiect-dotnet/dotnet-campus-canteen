using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Tests.Domain.Forecasting;

public sealed class StockNeedsCalculatorTests
{
    private static MenuItem AMenuItem(string name, params Ingredient[] ingredients) =>
        MenuItem.Create(Guid.Parse("00000000-0000-0000-0000-000000000001"), new Price(5m, Currency.EUR), name, ingredients: ingredients).Value;

    [Fact]
    public void Given_TwoMenuItems_When_CalculatingNeeds_Then_SplitsOrdersEvenlyAndRoundsUp()
    {
        // Arrange
        var menuItems = new[]
        {
            AMenuItem("Chicken Rice", Ingredient.Chicken, Ingredient.Rice),
            AMenuItem("Chicken Wrap", Ingredient.Chicken)
        };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(5, menuItems);

        // Assert
        needs[Ingredient.Chicken].Should().Be(5);
        needs[Ingredient.Rice].Should().Be(3);
        needs[Ingredient.Egg].Should().Be(0);
    }

    [Fact]
    public void Given_IngredientUsedTwiceInOneItem_When_CalculatingNeeds_Then_CountsBothPortions()
    {
        // Arrange
        var menuItems = new[] { AMenuItem("Double Fries", Ingredient.Potato, Ingredient.Potato) };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(7, menuItems);

        // Assert
        needs[Ingredient.Potato].Should().Be(14);
    }

    [Fact]
    public void Given_NoMenuItems_When_CalculatingNeeds_Then_ReturnsZeroForEveryIngredient()
    {
        // Arrange
        var menuItems = Array.Empty<MenuItem>();

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(100, menuItems);

        // Assert
        needs.Should().HaveCount(Enum.GetValues<Ingredient>().Length);
        needs.Values.Should().OnlyContain(n => n == 0);
    }

    [Fact]
    public void Given_ZeroPredictedOrders_When_CalculatingNeeds_Then_ReturnsZeroForEveryIngredient()
    {
        // Arrange
        var menuItems = new[] { AMenuItem("Omelette", Ingredient.Egg, Ingredient.Egg) };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(0, menuItems);

        // Assert
        needs.Values.Should().OnlyContain(n => n == 0);
    }

    [Fact]
    public void Given_NeedsAndStocks_When_ComparingWithStock_Then_ReturnsShortageOnlyWhereNeedExceedsStock()
    {
        // Arrange
        var needs = new Dictionary<Ingredient, int> { [Ingredient.Chicken] = 5, [Ingredient.Rice] = 3 };
        var stocks = new Dictionary<Ingredient, int> { [Ingredient.Chicken] = 2, [Ingredient.Rice] = 10, [Ingredient.Egg] = 4 };

        // Act
        var comparison = StockNeedsCalculator.CompareWithStock(needs, stocks);

        // Assert
        comparison.Should().BeEquivalentTo(new[]
        {
            new IngredientNeed(Ingredient.Chicken, 5, 2, 3),
            new IngredientNeed(Ingredient.Egg, 0, 4, 0),
            new IngredientNeed(Ingredient.Rice, 3, 10, 0)
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Given_NeededIngredientMissingFromStock_When_ComparingWithStock_Then_WholeNeedIsShortage()
    {
        // Arrange
        var needs = new Dictionary<Ingredient, int> { [Ingredient.Tomato] = 8 };
        var stocks = new Dictionary<Ingredient, int>();

        // Act
        var comparison = StockNeedsCalculator.CompareWithStock(needs, stocks);

        // Assert
        comparison.Should().ContainSingle().Which.Should().Be(new IngredientNeed(Ingredient.Tomato, 8, 0, 8));
    }
}

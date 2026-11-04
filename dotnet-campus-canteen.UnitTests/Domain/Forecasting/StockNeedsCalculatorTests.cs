using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Tests.Domain.Forecasting;

public sealed class StockNeedsCalculatorTests
{
    private static readonly Guid FirstId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid SecondId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private static MenuItem AMenuItem(Guid id, string name, params Ingredient[] ingredients) =>
        MenuItem.Create(id, new Price(5m, Currency.EUR), name, ingredients: ingredients).Value;

    private static MenuItem[] TwoProductsSharingChicken() =>
    [
        AMenuItem(FirstId, "Chicken Rice", Ingredient.Chicken, Ingredient.Rice),
        AMenuItem(SecondId, "Double Chicken Burger", Ingredient.Chicken, Ingredient.Chicken, Ingredient.Bun)
    ];

    [Fact]
    public void Given_TwoProductsWithSharedIngredient_When_CalculatingNeeds_Then_SumsPortionsTimesUsagePerProduct()
    {
        // Arrange
        var portions = new Dictionary<Guid, decimal> { [FirstId] = 10, [SecondId] = 4 };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(TwoProductsSharingChicken(), portions);

        // Assert
        needs[Ingredient.Chicken].Should().Be(18);
        needs[Ingredient.Rice].Should().Be(10);
        needs[Ingredient.Bun].Should().Be(4);
        needs[Ingredient.Egg].Should().Be(0);
    }

    [Fact]
    public void Given_FractionalPortions_When_CalculatingNeeds_Then_RoundsEachIngredientUp()
    {
        // Arrange
        var portions = new Dictionary<Guid, decimal> { [FirstId] = 2.5m, [SecondId] = 1.25m };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(TwoProductsSharingChicken(), portions);

        // Assert
        needs[Ingredient.Chicken].Should().Be(5);
        needs[Ingredient.Rice].Should().Be(3);
        needs[Ingredient.Bun].Should().Be(2);
    }

    [Fact]
    public void Given_UnevenDemand_When_CalculatingNeeds_Then_OnlyTheSoldProductCounts()
    {
        // Arrange
        var portions = new Dictionary<Guid, decimal> { [FirstId] = 0, [SecondId] = 4 };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(TwoProductsSharingChicken(), portions);

        // Assert
        needs[Ingredient.Rice].Should().Be(0);
        needs[Ingredient.Chicken].Should().Be(8);
    }

    [Fact]
    public void Given_ProductWithoutForecast_When_CalculatingNeeds_Then_ItAddsNothing()
    {
        // Arrange
        var portions = new Dictionary<Guid, decimal> { [SecondId] = 1 };

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(TwoProductsSharingChicken(), portions);

        // Assert
        needs[Ingredient.Rice].Should().Be(0);
        needs[Ingredient.Chicken].Should().Be(2);
    }

    [Fact]
    public void Given_NoMenuItems_When_CalculatingNeeds_Then_ReturnsZeroForEveryIngredient()
    {
        // Arrange
        var menuItems = Array.Empty<MenuItem>();

        // Act
        var needs = StockNeedsCalculator.CalculateNeeds(menuItems, new Dictionary<Guid, decimal>());

        // Assert
        needs.Should().HaveCount(Enum.GetValues<Ingredient>().Length);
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

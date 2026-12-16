using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.StockAlerts;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.StockAlerts;

public sealed class StockRiskCalculatorTests
{
    [Theory]
    [InlineData(0, 0, StockLevel.Ok)]        // nothing needed
    [InlineData(5, 0, StockLevel.Ok)]
    [InlineData(9, 10, StockLevel.Critical)] // does not cover the need
    [InlineData(0, 1, StockLevel.Critical)]
    [InlineData(10, 10, StockLevel.Warning)] // covers it, less than 20% to spare
    [InlineData(11, 10, StockLevel.Warning)]
    [InlineData(12, 10, StockLevel.Ok)]      // exactly 20% to spare
    [InlineData(13, 11, StockLevel.Warning)] // ceil(11 * 1.2) = 14
    [InlineData(14, 11, StockLevel.Ok)]
    public void Given_StockAndNeed_When_Classifying_Then_ReturnsTheLevel(int inStock, int needed, StockLevel expected)
    {
        StockRiskCalculator.Classify(inStock, needed, 20).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, StockLevel.Ok)]
    [InlineData(-5, StockLevel.Ok)]
    public void Given_NoOrNegativeMargin_When_StockCoversTheNeed_Then_ItIsNeverWarning(int margin, StockLevel expected)
    {
        StockRiskCalculator.Classify(10, 10, margin).Should().Be(expected);
    }

    [Fact]
    public void Given_AComparison_When_Evaluating_Then_ReturnsEveryIngredientWorstFirst()
    {
        // Arrange
        var comparison = new List<IngredientNeed>
        {
            new(Ingredient.Bread, 10, 100, 0),
            new(Ingredient.Potato, 50, 20, 30),
            new(Ingredient.Rice, 10, 11, 0),
            new(Ingredient.Chicken, 20, 15, 5),
        };

        // Act
        var risks = StockRiskCalculator.Evaluate(comparison, 20);

        // Assert
        risks.Select(r => (r.Ingredient, r.Level, r.Missing)).Should().Equal(
            (Ingredient.Potato, StockLevel.Critical, 30),
            (Ingredient.Chicken, StockLevel.Critical, 5),
            (Ingredient.Rice, StockLevel.Warning, 0),
            (Ingredient.Bread, StockLevel.Ok, 0));
    }

    [Fact]
    public void Given_ForecastAndOrders_When_ComputingRemainingPortions_Then_SubtractsAndNeverGoesBelowZero()
    {
        // Arrange
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        // Act
        var remaining = StockRiskCalculator.RemainingPortions(
            new Dictionary<Guid, int> { [a] = 30, [b] = 5, [c] = 8 },
            new Dictionary<Guid, int> { [a] = 10, [b] = 9 });

        // Assert
        remaining.Should().BeEquivalentTo(new Dictionary<Guid, decimal> { [a] = 20, [b] = 0, [c] = 8 });
    }
}

public sealed class StockAlertBookTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(30);

    private static IngredientRisk Risk(Ingredient ingredient, StockLevel level, int inStock = 5, int needed = 10) =>
        new(ingredient, inStock, needed, Math.Max(0, needed - inStock), level);

    [Fact]
    public void Given_AnIngredientEnteringCritical_When_Updating_Then_OneAlertIsSentAndItIsActive()
    {
        // Arrange
        var book = new StockAlertBook();

        // Act
        var changes = book.Update([Risk(Ingredient.Potato, StockLevel.Critical), Risk(Ingredient.Rice, StockLevel.Ok)], T0, Cooldown);

        // Assert
        changes.Should().ContainSingle().Which.Should().Be(
            new StockAlertChange(Ingredient.Potato, StockLevel.Critical, StockLevel.Ok, 5, 10, 5, false, T0));
        book.Active.Should().Equal(new ActiveStockAlert(Ingredient.Potato, StockLevel.Critical, T0));
    }

    [Fact]
    public void Given_TheSameLevelAgain_When_Updating_Then_NothingIsSent()
    {
        // Arrange
        var book = new StockAlertBook();
        book.Update([Risk(Ingredient.Potato, StockLevel.Warning)], T0, Cooldown);

        // Act: even long after the cooldown, an unchanged alert is not repeated.
        var changes = book.Update([Risk(Ingredient.Potato, StockLevel.Warning, inStock: 3)], T0.AddHours(5), Cooldown);

        // Assert
        changes.Should().BeEmpty();
    }

    [Fact]
    public void Given_AnEscalation_When_Updating_Then_TheNewLevelIsSentAndSinceIsKept()
    {
        // Arrange
        var book = new StockAlertBook();
        book.Update([Risk(Ingredient.Potato, StockLevel.Warning)], T0, Cooldown);

        // Act
        var changes = book.Update([Risk(Ingredient.Potato, StockLevel.Critical)], T0.AddMinutes(1), Cooldown);

        // Assert
        changes.Should().ContainSingle().Which.Should().Match<StockAlertChange>(c =>
            c.Level == StockLevel.Critical && c.PreviousLevel == StockLevel.Warning && !c.Resolved);
        book.Active.Single().Since.Should().Be(T0);
    }

    [Fact]
    public void Given_StockBackToSafe_When_Updating_Then_OneResolvedMessageIsSentAndTheAlertIsGone()
    {
        // Arrange
        var book = new StockAlertBook();
        book.Update([Risk(Ingredient.Potato, StockLevel.Critical)], T0, Cooldown);

        // Act
        var changes = book.Update([Risk(Ingredient.Potato, StockLevel.Ok, inStock: 50)], T0.AddMinutes(2), Cooldown);
        var again = book.Update([Risk(Ingredient.Potato, StockLevel.Ok, inStock: 50)], T0.AddMinutes(3), Cooldown);

        // Assert
        changes.Should().ContainSingle().Which.Should().Be(
            new StockAlertChange(Ingredient.Potato, StockLevel.Ok, StockLevel.Critical, 50, 10, 0, true, T0.AddMinutes(2)));
        again.Should().BeEmpty();
        book.Active.Should().BeEmpty();
    }

    [Fact]
    public void Given_FlappingWithinTheCooldown_When_Updating_Then_TheSameLevelIsNotSentTwice()
    {
        // Arrange
        var book = new StockAlertBook();
        book.Update([Risk(Ingredient.Potato, StockLevel.Critical)], T0, Cooldown);
        book.Update([Risk(Ingredient.Potato, StockLevel.Ok)], T0.AddMinutes(5), Cooldown);

        // Act: critical again 10 minutes after the first alert.
        var changes = book.Update([Risk(Ingredient.Potato, StockLevel.Critical)], T0.AddMinutes(10), Cooldown);

        // Assert: not sent, but still tracked as active (the GET endpoint shows it).
        changes.Should().BeEmpty();
        book.Active.Should().Equal(new ActiveStockAlert(Ingredient.Potato, StockLevel.Critical, T0.AddMinutes(10)));
    }

    [Fact]
    public void Given_TheCooldownHasPassed_When_TheLevelReturns_Then_ItIsSentAgain()
    {
        // Arrange
        var book = new StockAlertBook();
        book.Update([Risk(Ingredient.Potato, StockLevel.Critical)], T0, Cooldown);
        book.Update([Risk(Ingredient.Potato, StockLevel.Ok)], T0.AddMinutes(5), Cooldown);

        // Act: exactly at the end of the cooldown.
        var changes = book.Update([Risk(Ingredient.Potato, StockLevel.Critical)], T0.Add(Cooldown), Cooldown);

        // Assert
        changes.Should().ContainSingle().Which.Level.Should().Be(StockLevel.Critical);
    }

    [Fact]
    public void Given_SeveralIngredients_When_Updating_Then_EachHasItsOwnAlertAndActiveIsWorstFirst()
    {
        // Arrange
        var book = new StockAlertBook();

        // Act
        var changes = book.Update(
            [Risk(Ingredient.Rice, StockLevel.Warning), Risk(Ingredient.Potato, StockLevel.Critical), Risk(Ingredient.Bread, StockLevel.Critical)],
            T0, Cooldown);

        // Assert
        changes.Should().HaveCount(3);
        book.Active.Select(a => a.Ingredient).Should().Equal(Ingredient.Potato, Ingredient.Bread, Ingredient.Rice);
    }
}

public sealed class ShoppingListCalculatorTests
{
    [Fact]
    public void Given_NeedsStockAndPrices_When_Building_Then_AddsTheMarginSubtractsTheStockAndPricesTheRest()
    {
        // Arrange
        var needs = new Dictionary<Ingredient, int> { [Ingredient.Potato] = 100, [Ingredient.Rice] = 10, [Ingredient.Bread] = 0, [Ingredient.Egg] = 7 };
        var stock = new Dictionary<Ingredient, int> { [Ingredient.Potato] = 30, [Ingredient.Rice] = 50 };
        var prices = new Dictionary<Ingredient, decimal> { [Ingredient.Potato] = 0.35m, [Ingredient.Rice] = 1m };

        // Act
        var lines = ShoppingListCalculator.Build(needs, stock, prices, 10);

        // Assert: Bread is not needed; Egg has no price (cost 0); Rice is covered.
        lines.Should().Equal(
            new ShoppingListLine(Ingredient.Potato, 100, 110, 30, 80, 0.35m, 28.00m),
            new ShoppingListLine(Ingredient.Egg, 7, 8, 0, 8, 0m, 0m),
            new ShoppingListLine(Ingredient.Rice, 10, 11, 50, 0, 1m, 0m));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(100, 20)]
    [InlineData(-10, 10)]  // clamped to 0
    [InlineData(500, 20)]  // clamped to 100
    public void Given_AMargin_When_Building_Then_ItIsAppliedWithinItsLimits(int margin, int expectedWithMargin)
    {
        // Act
        var line = ShoppingListCalculator.Build(
            new Dictionary<Ingredient, int> { [Ingredient.Rice] = 10 }, new Dictionary<Ingredient, int>(), new Dictionary<Ingredient, decimal>(), margin).Single();

        // Assert
        line.NeededWithMargin.Should().Be(expectedWithMargin);
        line.ToBuy.Should().Be(expectedWithMargin);
    }

    [Fact]
    public void Given_NothingNeeded_When_Building_Then_TheListIsEmpty()
    {
        ShoppingListCalculator.Build(new Dictionary<Ingredient, int> { [Ingredient.Rice] = 0 }, new Dictionary<Ingredient, int>(), new Dictionary<Ingredient, decimal>(), 10)
            .Should().BeEmpty();
    }
}

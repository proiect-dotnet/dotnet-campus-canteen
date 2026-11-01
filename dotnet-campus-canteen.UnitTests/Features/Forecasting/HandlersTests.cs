using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;
using dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Features.Forecasting;

public sealed class GetOrderForecastHandlerTests
{
    private static GetOrderForecastHandler CreateHandler(FakeDemandForecaster forecaster) =>
        new(new FakeOrderHistoryProvider(), forecaster, NullLogger<GetOrderForecastHandler>.Instance);

    [Fact]
    public async Task Given_ValidDays_When_Handling_Then_ReturnsOneEntryPerDayStartingAfterHistory()
    {
        // Arrange
        var forecaster = new FakeDemandForecaster { OrdersPerDay = 42 };
        var handler = CreateHandler(forecaster);

        // Act
        var result = await handler.HandleAsync(new GetOrderForecastQuery(3));

        // Assert
        result.IsSuccess.Should().BeTrue();
        var lastDay = FakeOrderHistoryProvider.LastDay;
        result.Value.Should().Equal(
            new GetOrderForecastResponse(lastDay.AddDays(1), 42),
            new GetOrderForecastResponse(lastDay.AddDays(2), 42),
            new GetOrderForecastResponse(lastDay.AddDays(3), 42));
    }

    [Fact]
    public async Task Given_NoDays_When_Handling_Then_UsesDefaultHorizonOfSevenDays()
    {
        // Arrange
        var forecaster = new FakeDemandForecaster();
        var handler = CreateHandler(forecaster);

        // Act
        var result = await handler.HandleAsync(new GetOrderForecastQuery(null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(7);
        forecaster.LastHorizon.Should().Be(7);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(-1)]
    public async Task Given_DaysOutOfRange_When_Handling_Then_ReturnsInvalidForecastHorizonWithoutForecasting(int days)
    {
        // Arrange
        var forecaster = new FakeDemandForecaster();
        var handler = CreateHandler(forecaster);

        // Act
        var result = await handler.HandleAsync(new GetOrderForecastQuery(days));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidForecastHorizon");
        forecaster.LastHorizon.Should().BeNull();
    }
}

public sealed class GetStockNeedsHandlerTests
{
    private static MenuItem AMenuItem(string name, params Ingredient[] ingredients) =>
        MenuItem.Create(Guid.Parse("00000000-0000-0000-0000-000000000001"), new Price(5m, Currency.EUR), name, ingredients: ingredients).Value;

    [Fact]
    public async Task Given_MenuAndStock_When_Handling_Then_ReturnsNeedsStockAndShortagePerIngredient()
    {
        // Arrange
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(AMenuItem("Burger", Ingredient.Bun, Ingredient.BeefPatty));
        menuRepo.Items.Add(AMenuItem("Fries", Ingredient.Potato, Ingredient.Potato));
        var stockRepo = new FakeStockRepository();
        stockRepo.SetStock(Ingredient.Bun, 4);
        stockRepo.SetStock(Ingredient.Potato, 50);
        var forecaster = new FakeDemandForecaster { OrdersPerDay = 10 };
        var handler = new GetStockNeedsHandler(new FakeOrderHistoryProvider(), forecaster, menuRepo, stockRepo, NullLogger<GetStockNeedsHandler>.Instance);

        // Act
        var result = await handler.HandleAsync(new GetStockNeedsQuery(2));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Days.Should().Be(2);
        result.Value.TotalPredictedOrders.Should().Be(20);
        result.Value.MenuItemCount.Should().Be(2);
        result.Value.Ingredients.Should().HaveCount(Enum.GetValues<Ingredient>().Length);
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.Bun, 10, 4, 6));
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.BeefPatty, 10, 0, 10));
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.Potato, 20, 50, 0));
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.Rice, 0, 0, 0));
    }

    [Fact]
    public async Task Given_ValidQuery_When_Handling_Then_DoesNotChangeStock()
    {
        // Arrange
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(AMenuItem("Burger", Ingredient.Bun));
        var stockRepo = new FakeStockRepository();
        stockRepo.SetStock(Ingredient.Bun, 4);
        var handler = new GetStockNeedsHandler(new FakeOrderHistoryProvider(), new FakeDemandForecaster(), menuRepo, stockRepo, NullLogger<GetStockNeedsHandler>.Instance);

        // Act
        await handler.HandleAsync(new GetStockNeedsQuery(7));

        // Assert
        stockRepo.GetAllStocks().Should().Equal(new Dictionary<Ingredient, int> { [Ingredient.Bun] = 4 });
        menuRepo.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_NoMenuItems_When_Handling_Then_ReturnsZeroNeeds()
    {
        // Arrange
        var stockRepo = new FakeStockRepository();
        stockRepo.SetStock(Ingredient.Egg, 3);
        var handler = new GetStockNeedsHandler(new FakeOrderHistoryProvider(), new FakeDemandForecaster(), new FakeMenuItemRepository(), stockRepo, NullLogger<GetStockNeedsHandler>.Instance);

        // Act
        var result = await handler.HandleAsync(new GetStockNeedsQuery(null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Days.Should().Be(7);
        result.Value.MenuItemCount.Should().Be(0);
        result.Value.Ingredients.Should().OnlyContain(n => n.Needed == 0 && n.Shortage == 0);
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.Egg, 0, 3, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task Given_DaysOutOfRange_When_Handling_Then_ReturnsInvalidForecastHorizonWithoutForecasting(int days)
    {
        // Arrange
        var forecaster = new FakeDemandForecaster();
        var handler = new GetStockNeedsHandler(new FakeOrderHistoryProvider(), forecaster, new FakeMenuItemRepository(), new FakeStockRepository(), NullLogger<GetStockNeedsHandler>.Instance);

        // Act
        var result = await handler.HandleAsync(new GetStockNeedsQuery(days));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidForecastHorizon");
        forecaster.LastHorizon.Should().BeNull();
    }
}

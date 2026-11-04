using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;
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
        var forecaster = new FakeDemandForecaster { OrdersPerDay = 42, IntervalMargin = 5 };
        var handler = CreateHandler(forecaster);

        // Act
        var result = await handler.HandleAsync(new GetOrderForecastQuery(3));

        // Assert
        result.IsSuccess.Should().BeTrue();
        var lastDay = FakeOrderHistoryProvider.LastDay;
        result.Value.Should().Equal(
            new GetOrderForecastResponse(lastDay.AddDays(1), 42, 37, 47),
            new GetOrderForecastResponse(lastDay.AddDays(2), 42, 37, 47),
            new GetOrderForecastResponse(lastDay.AddDays(3), 42, 37, 47));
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

public sealed class GetMenuItemForecastHandlerTests
{
    private static readonly Guid FirstId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid SecondId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private static MenuItem AMenuItem(Guid id, string name) =>
        MenuItem.Create(id, new Price(5m, Currency.EUR), name).Value;

    private static FakeMenuItemRepository TwoItems()
    {
        var repo = new FakeMenuItemRepository();
        repo.Items.Add(AMenuItem(FirstId, "Burger"));
        repo.Items.Add(AMenuItem(SecondId, "Fries"));
        return repo;
    }

    private static GetMenuItemForecastHandler CreateHandler(FakeMenuItemRepository repo, FakeMenuItemDemandForecaster forecaster) =>
        new(repo, forecaster, NullLogger<GetMenuItemForecastHandler>.Instance);

    [Fact]
    public async Task Given_NoMenuItemId_When_Handling_Then_ReturnsAllProductsWithDatedValuesAndMethod()
    {
        // Arrange
        var forecaster = new FakeMenuItemDemandForecaster { Method = ForecastMethod.Baseline };
        forecaster.PortionsPerDay[FirstId] = 5;
        forecaster.PortionsPerDay[SecondId] = 8;
        var handler = CreateHandler(TwoItems(), forecaster);

        // Act
        var result = await handler.HandleAsync(new GetMenuItemForecastQuery(2, null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        var firstDay = FakeMenuItemDemandForecaster.FirstDay;
        result.Value.Should().BeEquivalentTo(new[]
        {
            new GetMenuItemForecastResponse(FirstId, "Burger", "baseline", [new MenuItemForecastDayDto(firstDay, 5, 4, 6), new MenuItemForecastDayDto(firstDay.AddDays(1), 5, 4, 6)]),
            new GetMenuItemForecastResponse(SecondId, "Fries", "baseline", [new MenuItemForecastDayDto(firstDay, 8, 7, 9), new MenuItemForecastDayDto(firstDay.AddDays(1), 8, 7, 9)])
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Given_ExistingMenuItemId_When_Handling_Then_ReturnsOnlyThatProduct()
    {
        // Arrange
        var handler = CreateHandler(TwoItems(), new FakeMenuItemDemandForecaster());

        // Act
        var result = await handler.HandleAsync(new GetMenuItemForecastQuery(2, SecondId));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle().Which.MenuItemId.Should().Be(SecondId);
    }

    [Fact]
    public async Task Given_UnknownMenuItemId_When_Handling_Then_ReturnsMenuItemNotFoundWithoutForecasting()
    {
        // Arrange
        var forecaster = new FakeMenuItemDemandForecaster();
        var handler = CreateHandler(TwoItems(), forecaster);

        // Act
        var result = await handler.HandleAsync(new GetMenuItemForecastQuery(2, Guid.Parse("00000000-0000-0000-0000-000000000099")));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("MenuItemNotFound");
        forecaster.LastHorizon.Should().BeNull();
    }

    [Fact]
    public async Task Given_NoDays_When_Handling_Then_UsesDefaultHorizonOfSevenDays()
    {
        // Arrange
        var forecaster = new FakeMenuItemDemandForecaster();
        var handler = CreateHandler(TwoItems(), forecaster);

        // Act
        var result = await handler.HandleAsync(new GetMenuItemForecastQuery(null, null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        forecaster.LastHorizon.Should().Be(7);
    }

    [Fact]
    public async Task Given_EmptyMenu_When_Handling_Then_ReturnsEmptyList()
    {
        // Arrange
        var handler = CreateHandler(new FakeMenuItemRepository(), new FakeMenuItemDemandForecaster());

        // Act
        var result = await handler.HandleAsync(new GetMenuItemForecastQuery(7, null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task Given_DaysOutOfRange_When_Handling_Then_ReturnsInvalidForecastHorizonWithoutForecasting(int days)
    {
        // Arrange
        var forecaster = new FakeMenuItemDemandForecaster();
        var handler = CreateHandler(TwoItems(), forecaster);

        // Act
        var result = await handler.HandleAsync(new GetMenuItemForecastQuery(days, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidForecastHorizon");
        forecaster.LastHorizon.Should().BeNull();
    }
}

public sealed class GetStockNeedsHandlerTests
{
    private static readonly Guid BurgerId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid DoubleBurgerId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private static MenuItem AMenuItem(Guid id, string name, params Ingredient[] ingredients) =>
        MenuItem.Create(id, new Price(5m, Currency.EUR), name, ingredients: ingredients).Value;

    private static GetStockNeedsHandler CreateHandler(FakeMenuItemDemandForecaster forecaster, FakeMenuItemRepository menuRepo, FakeStockRepository stockRepo) =>
        new(forecaster, menuRepo, stockRepo, NullLogger<GetStockNeedsHandler>.Instance);

    [Fact]
    public async Task Given_TwoProductsSharingAnIngredient_When_Handling_Then_ReturnsExactNeedsStockAndShortage()
    {
        // Arrange: over 2 days, Burger sells 20 portions and DoubleBurger sells 6 portions
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(AMenuItem(BurgerId, "Burger", Ingredient.Bun, Ingredient.BeefPatty));
        menuRepo.Items.Add(AMenuItem(DoubleBurgerId, "Double Burger", Ingredient.Bun, Ingredient.BeefPatty, Ingredient.BeefPatty));
        var stockRepo = new FakeStockRepository();
        stockRepo.SetStock(Ingredient.Bun, 30);
        stockRepo.SetStock(Ingredient.BeefPatty, 12);
        var forecaster = new FakeMenuItemDemandForecaster();
        forecaster.PortionsPerDay[BurgerId] = 10;
        forecaster.PortionsPerDay[DoubleBurgerId] = 3;
        var handler = CreateHandler(forecaster, menuRepo, stockRepo);

        // Act
        var result = await handler.HandleAsync(new GetStockNeedsQuery(2));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Days.Should().Be(2);
        result.Value.TotalPredictedOrders.Should().Be(26);
        result.Value.MenuItemCount.Should().Be(2);
        result.Value.Ingredients.Should().HaveCount(Enum.GetValues<Ingredient>().Length);
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.Bun, 26, 30, 0));
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.BeefPatty, 32, 12, 20));
        result.Value.Ingredients.Should().ContainEquivalentOf(new StockNeedDto(Ingredient.Rice, 0, 0, 0));
    }

    [Fact]
    public async Task Given_ValidQuery_When_Handling_Then_DoesNotChangeStock()
    {
        // Arrange
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(AMenuItem(BurgerId, "Burger", Ingredient.Bun));
        var stockRepo = new FakeStockRepository();
        stockRepo.SetStock(Ingredient.Bun, 4);
        var forecaster = new FakeMenuItemDemandForecaster();
        forecaster.PortionsPerDay[BurgerId] = 10;
        var handler = CreateHandler(forecaster, menuRepo, stockRepo);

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
        var handler = CreateHandler(new FakeMenuItemDemandForecaster(), new FakeMenuItemRepository(), stockRepo);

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
        var forecaster = new FakeMenuItemDemandForecaster();
        var handler = CreateHandler(forecaster, new FakeMenuItemRepository(), new FakeStockRepository());

        // Act
        var result = await handler.HandleAsync(new GetStockNeedsQuery(days));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidForecastHorizon");
        forecaster.LastHorizon.Should().BeNull();
    }
}

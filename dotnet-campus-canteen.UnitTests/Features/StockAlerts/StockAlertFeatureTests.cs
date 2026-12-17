using System.Text;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.StockAlerts;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.StockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.CheckStockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.GetShoppingList;
using dotnet_campus_canteen.Features.StockAlerts.GetStockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.Realtime;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Features.StockAlerts;

public sealed class StockAlertFeatureTests
{
    // DailyMenu.Create rejects past dates using the real clock, so the fake clock starts from the real today.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);
    private static readonly DateOnly Tomorrow = Today.AddDays(1);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(Today.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));
    private readonly FakeMenuItemDemandForecaster _forecaster = new();
    private readonly FakeMenuItemRepository _menuItems = new();
    private readonly FakeDailyMenuRepository _dailyMenus = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly PricedStockRepository _stock = new();
    private readonly RecordingStockAlertNotifier _notifier = new();
    private readonly StockAlertState _state = new();

    private MenuItem _fries = null!;
    private MenuItem _burger = null!;

    private void SeedCatalog(int friesPerDay = 40, int burgersPerDay = 10)
    {
        _fries = MenuItem.Create(Guid.NewGuid(), new Price(8m, Currency.RON), "Cartofi prăjiți", ingredients: [Ingredient.Potato]).Value;
        _burger = MenuItem.Create(Guid.NewGuid(), new Price(20m, Currency.RON), "Burger", ingredients: [Ingredient.Bun, Ingredient.BeefPatty]).Value;
        _menuItems.Items.AddRange([_fries, _burger]);
        _forecaster.PortionsPerDay[_fries.Id] = friesPerDay;
        _forecaster.PortionsPerDay[_burger.Id] = burgersPerDay;
    }

    private StockDemandService Demand() => new(_forecaster, _menuItems, _dailyMenus, _orders, _stock, TestCanteenClock.Over(_clock));

    private StockAlertEvaluator Evaluator(StockAlertOptions? options = null) =>
        new(Demand(), _state, _clock, Options.Create(options ?? new StockAlertOptions()));

    private CheckStockAlertsHandler CheckHandler(StockAlertOptions? options = null) =>
        new(Evaluator(options), _state, _notifier, _clock, Options.Create(options ?? new StockAlertOptions()), NullLogger<CheckStockAlertsHandler>.Instance);

    private GetShoppingListHandler ShoppingHandler(StockAlertOptions? options = null) =>
        new(Demand(), _stock, Options.Create(options ?? new StockAlertOptions()), NullLogger<GetShoppingListHandler>.Instance);

    private void AddOrderFor(DateOnly date, MenuItem item, int quantity, OrderStatus? cancel = null)
    {
        var start = date.ToDateTime(new TimeOnly(12, 0));
        var line = OrderLine.Create(Guid.NewGuid(), item.Id, quantity, item.Price).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), PickupWindow.Create(start, start.AddMinutes(15)).Value, [line]).Value;
        if (cancel == OrderStatus.Cancelled)
        {
            order.Cancel();
        }

        _orders.Orders.Add(order);
    }

    // ---- StockDemandService ----

    [Fact]
    public async Task Given_NoPublishedMenu_When_GettingTomorrowsDemand_Then_UsesTheWholeCatalogMinusPlacedOrders()
    {
        // Arrange
        SeedCatalog();
        AddOrderFor(Tomorrow, _fries, 15);
        AddOrderFor(Tomorrow, _burger, 3, OrderStatus.Cancelled); // cancelled orders do not count
        AddOrderFor(Today, _fries, 100);                           // another day does not count
        _stock.SetStock(Ingredient.Potato, 20);

        // Act
        var result = await Demand().GetDemandAsync(Tomorrow);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var demand = result.Value;
        demand.Date.Should().Be(Tomorrow);
        demand.UsesPublishedMenu.Should().BeFalse();
        demand.MenuItemCount.Should().Be(2);
        demand.PredictedPortions.Should().Be(50);
        demand.OrderedPortions.Should().Be(15);
        demand.RemainingPortions.Should().Be(35);
        demand.Needs[Ingredient.Potato].Should().Be(25);
        demand.Needs[Ingredient.Bun].Should().Be(10);
        demand.Comparison.Single(c => c.Ingredient == Ingredient.Potato).Shortage.Should().Be(5);
        _forecaster.LastHorizon.Should().Be(1);
    }

    [Fact]
    public async Task Given_APublishedMenu_When_GettingTheDemand_Then_OnlyItsDishesCount()
    {
        // Arrange
        SeedCatalog();
        var menu = DailyMenu.Create(Guid.NewGuid(), Tomorrow, Tomorrow).Value;
        menu.AddMenuItem(_burger.Id);
        _dailyMenus.Menus.Add(menu);

        // Act
        var demand = (await Demand().GetDemandAsync(Tomorrow)).Value;

        // Assert
        demand.UsesPublishedMenu.Should().BeTrue();
        demand.MenuItemCount.Should().Be(1);
        demand.Needs[Ingredient.Potato].Should().Be(0);
        demand.Needs[Ingredient.BeefPatty].Should().Be(10);
    }

    [Fact]
    public async Task Given_AnEmptyPublishedMenu_When_GettingTheDemand_Then_FallsBackToTheCatalog()
    {
        // Arrange
        SeedCatalog();
        _dailyMenus.Menus.Add(DailyMenu.Create(Guid.NewGuid(), Tomorrow, Tomorrow).Value);

        // Act
        var demand = (await Demand().GetDemandAsync(Tomorrow)).Value;

        // Assert
        demand.UsesPublishedMenu.Should().BeFalse();
        demand.MenuItemCount.Should().Be(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(15)]
    public async Task Given_ADayOutsideTheForecast_When_GettingTheDemand_Then_ReturnsInvalidStockDemandDate(int daysAhead)
    {
        // Act
        var result = await Demand().GetDemandAsync(Today.AddDays(daysAhead));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidStockDemandDate");
    }

    [Fact]
    public async Task Given_AClockInAnotherTimeZone_When_GettingTheNextForecastDay_Then_ItFollowsTheLocalCalendar()
    {
        // Arrange: 23:30 UTC is already the next day in Bucharest (UTC+2 in December).
        var utcNow = new DateTimeOffset(2026, 12, 16, 23, 30, 0, TimeSpan.Zero);
        var provider = new FakeTimeProvider(utcNow);
        var service = new StockDemandService(_forecaster, _menuItems, _dailyMenus, _orders, _stock,
            TestCanteenClock.Over(provider, "Europe/Bucharest"));
        var utcService = new StockDemandService(_forecaster, _menuItems, _dailyMenus, _orders, _stock,
            TestCanteenClock.Over(provider, "UTC"));

        // Act / Assert
        service.NextForecastDay().Should().Be(new DateOnly(2026, 12, 18));
        utcService.NextForecastDay().Should().Be(new DateOnly(2026, 12, 17));
    }

    // ---- GET /stock-alerts ----

    [Fact]
    public async Task Given_ShortAndTightStock_When_GettingAlerts_Then_ReturnsLevelsWorstFirstWithoutSendingAnything()
    {
        // Arrange: need potato 40, bun 10, beef 10.
        SeedCatalog();
        _stock.SetStock(Ingredient.Potato, 25);    // critical
        _stock.SetStock(Ingredient.Bun, 11);       // warning (< 12)
        _stock.SetStock(Ingredient.BeefPatty, 50); // ok
        var handler = new GetStockAlertsHandler(Evaluator(), NullLogger<GetStockAlertsHandler>.Instance);

        // Act
        var result = await handler.HandleAsync(new GetStockAlertsQuery());

        // Assert
        var body = result.Value;
        body.Date.Should().Be(Tomorrow);
        body.WarningMarginPercent.Should().Be(20);
        body.Items.Take(2).Select(i => (i.Ingredient, i.Level, i.Missing)).Should().Equal(
            (Ingredient.Potato, StockLevel.Critical, 15),
            (Ingredient.Bun, StockLevel.Warning, 0));
        body.Items.Should().HaveCount(Enum.GetValues<Ingredient>().Length);
        body.Active.Select(a => (a.Ingredient, a.Level, a.Since)).Should().Equal(
            (Ingredient.Potato, StockLevel.Critical, _clock.UtcNow),
            (Ingredient.Bun, StockLevel.Warning, _clock.UtcNow));
        _notifier.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AnInvalidDemandDate_When_Evaluating_Then_TheErrorIsReturned()
    {
        // Arrange
        var handler = new GetStockAlertsHandler(new FailingEvaluator(), NullLogger<GetStockAlertsHandler>.Instance);
        var check = new CheckStockAlertsHandler(new FailingEvaluator(), _state, _notifier, _clock, Options.Create(new StockAlertOptions()), NullLogger<CheckStockAlertsHandler>.Instance);

        // Act / Assert
        (await handler.HandleAsync(new GetStockAlertsQuery())).Error!.Code.Should().Be("Boom");
        (await check.HandleAsync(new CheckStockAlertsCommand())).Error!.Code.Should().Be("Boom");
    }

    // ---- POST /stock-alerts/check ----

    [Fact]
    public async Task Given_StockRunsShortThenIsRestocked_When_Checking_Then_OneAlertAndOneResolutionAreSent()
    {
        // Arrange
        SeedCatalog();
        _stock.SetStock(Ingredient.Potato, 100);
        _stock.SetStock(Ingredient.Bun, 100);
        _stock.SetStock(Ingredient.BeefPatty, 100);
        var handler = CheckHandler();

        // Act 1: everything fine.
        var first = await handler.HandleAsync(new CheckStockAlertsCommand());

        // Act 2: potato drops under the need.
        _stock.SetStock(Ingredient.Potato, 10);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var second = await handler.HandleAsync(new CheckStockAlertsCommand());

        // Act 3: same situation a minute later -> no duplicate.
        _clock.Advance(TimeSpan.FromMinutes(1));
        var third = await handler.HandleAsync(new CheckStockAlertsCommand());

        // Act 4: restocked.
        _stock.SetStock(Ingredient.Potato, 200);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var fourth = await handler.HandleAsync(new CheckStockAlertsCommand());

        // Assert
        first.Value.Sent.Should().BeEmpty();
        second.Value.Sent.Should().ContainSingle().Which.Should().Match<StockAlertChangeDto>(c =>
            c.Ingredient == Ingredient.Potato && c.Level == StockLevel.Critical && c.Missing == 30 && !c.Resolved);
        second.Value.State.Active.Should().ContainSingle().Which.Since.Should().Be(_clock.UtcNow.AddMinutes(-2));
        third.Value.Sent.Should().BeEmpty();
        third.Value.State.Active.Single().Since.Should().Be(second.Value.State.Active.Single().Since);
        fourth.Value.Sent.Should().ContainSingle().Which.Resolved.Should().BeTrue();
        fourth.Value.State.Active.Should().BeEmpty();
        _notifier.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_FlappingWithinTheCooldown_When_Checking_Then_TheSecondCriticalIsNotPushedButStaysVisible()
    {
        // Arrange
        SeedCatalog();
        _stock.SetStock(Ingredient.Bun, 100);
        _stock.SetStock(Ingredient.BeefPatty, 100);
        var handler = CheckHandler(new StockAlertOptions { CooldownMinutes = 30 });

        // Act
        _stock.SetStock(Ingredient.Potato, 0);
        await handler.HandleAsync(new CheckStockAlertsCommand());
        _stock.SetStock(Ingredient.Potato, 500);
        _clock.Advance(TimeSpan.FromMinutes(5));
        await handler.HandleAsync(new CheckStockAlertsCommand());
        _stock.SetStock(Ingredient.Potato, 0);
        _clock.Advance(TimeSpan.FromMinutes(5));
        var third = await handler.HandleAsync(new CheckStockAlertsCommand());

        // Assert: critical, resolved, (critical suppressed)
        _notifier.Sent.Select(c => c.Resolved).Should().Equal(false, true);
        third.Value.Sent.Should().BeEmpty();
        third.Value.State.Active.Should().ContainSingle(a => a.Ingredient == Ingredient.Potato);
    }

    [Fact]
    public async Task Given_TheBackgroundService_When_RunningOnce_Then_ItChecksThroughTheHandlerAndSurvivesErrors()
    {
        // Arrange
        SeedCatalog();
        var services = new ServiceCollection();
        services.AddScoped<ICommandHandler<CheckStockAlertsCommand, CheckStockAlertsResponse>>(_ => CheckHandler());
        using var provider = services.BuildServiceProvider();
        var service = new StockAlertBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(), _clock, Options.Create(new StockAlertOptions()), NullLogger<StockAlertBackgroundService>.Instance);
        var broken = new StockAlertBackgroundService(
            new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), _clock,
            Options.Create(new StockAlertOptions()), NullLogger<StockAlertBackgroundService>.Instance);

        // Act
        await service.RunOnceAsync();
        var failing = async () => await broken.RunOnceAsync();

        // Assert: potato, bun and beef have no stock -> 3 critical alerts.
        _notifier.Sent.Should().HaveCount(3).And.OnlyContain(c => c.Level == StockLevel.Critical);
        await failing.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Given_TheBackgroundCheckIsEnabled_When_TheIntervalPasses_Then_ItChecksAndStopsCleanly()
    {
        // Arrange
        SeedCatalog();
        var services = new ServiceCollection();
        services.AddScoped<ICommandHandler<CheckStockAlertsCommand, CheckStockAlertsResponse>>(_ => CheckHandler());
        using var provider = services.BuildServiceProvider();
        var service = new StockAlertBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(), new FastTimerTimeProvider(),
            Options.Create(new StockAlertOptions { CheckIntervalSeconds = 10 }), NullLogger<StockAlertBackgroundService>.Instance);

        // Act: start and wait (at most 5 s) until the first tick has run the check.
        await service.StartAsync(CancellationToken.None);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (_notifier.Sent.Count == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }
        await service.StopAsync(CancellationToken.None);

        // Assert
        _notifier.Sent.Should().HaveCount(3);
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_TheDemandCannotBeComputed_When_Evaluating_Then_TheErrorIsReturned()
    {
        // Arrange
        var evaluator = new StockAlertEvaluator(new FailingDemand(), _state, _clock, Options.Create(new StockAlertOptions()));

        // Act
        var result = await evaluator.EvaluateAsync();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidStockDemandDate");
    }

    [Fact]
    public async Task Given_TheBackgroundCheckIsDisabled_When_Starting_Then_ItReturnsImmediately()
    {
        // Arrange
        var service = new StockAlertBackgroundService(
            new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), _clock,
            Options.Create(new StockAlertOptions { BackgroundCheckEnabled = false }), NullLogger<StockAlertBackgroundService>.Instance);

        // Act
        await service.StartAsync(CancellationToken.None);

        // Assert: ExecuteAsync runs on the thread pool, so wait for it (it must finish on its own, without a stop).
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        service.ExecuteTask.IsCompletedSuccessfully.Should().BeTrue();
    }

    // ---- Shopping list ----

    [Fact]
    public async Task Given_NoQuery_When_GettingTheShoppingList_Then_UsesTomorrowAndTheConfiguredMargin()
    {
        // Arrange
        SeedCatalog();
        _stock.SetStock(Ingredient.Potato, 30);
        _stock.SetPrice(Ingredient.Potato, 0.5m);
        _stock.SetPrice(Ingredient.Bun, 1m);

        // Act
        var result = await ShoppingHandler().HandleAsync(new GetShoppingListQuery(null, null));

        // Assert: potato 40 * 1.1 = 44 - 30 = 14; bun 11; beef 11.
        var list = result.Value;
        list.Date.Should().Be(Tomorrow);
        list.MarginPercent.Should().Be(10);
        list.Items.Select(i => (i.Ingredient, i.ToBuy, i.EstimatedCost)).Should().Equal(
            (Ingredient.Bun, 11, 11.00m),
            (Ingredient.Potato, 14, 7.00m),
            (Ingredient.BeefPatty, 11, 0m));
        list.TotalEstimatedCost.Should().Be(18.00m);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Given_AnInvalidMargin_When_GettingTheShoppingList_Then_ReturnsInvalidShoppingListMargin(int margin)
    {
        // Act
        var result = await ShoppingHandler().HandleAsync(new GetShoppingListQuery(null, margin));

        // Assert
        result.Error!.Code.Should().Be("InvalidShoppingListMargin");
    }

    [Fact]
    public async Task Given_ADateOutsideTheForecast_When_GettingTheShoppingList_Then_ReturnsInvalidStockDemandDate()
    {
        // Act
        var result = await ShoppingHandler().HandleAsync(new GetShoppingListQuery(Today, 10));

        // Assert
        result.Error!.Code.Should().Be("InvalidStockDemandDate");
    }

    [Fact]
    public void Given_AShoppingList_When_WritingCsv_Then_ItIsUtf8WithBomAndInvariantNumbers()
    {
        // Arrange
        var list = new GetShoppingListResponse(Tomorrow, 10, false, 2, 50, 0, 7.5m,
            [new ShoppingListLineDto(Ingredient.Potato, 40, 44, 30, 14, 0.5m, 7m)]);

        // Act
        var bytes = ShoppingListCsv.Write(list);

        // Assert
        bytes.Take(3).Should().Equal(Encoding.UTF8.GetPreamble());
        Encoding.UTF8.GetString(bytes[3..]).Should().Be(
            "Ingredient,Necesar,Necesar cu marjă,În stoc,De cumpărat,Preț unitar,Cost estimat\r\n" +
            "Potato,40,44,30,14,0.50,7.00\r\n");
        ShoppingListCsv.FileName(new DateOnly(2026, 12, 17)).Should().Be("lista-cumparaturi-2026-12-17.csv");
    }

    // ---- Options ----

    [Fact]
    public void Given_OutOfRangeOptions_When_Reading_Then_TheDefaultsAreUsed()
    {
        // Arrange
        var options = new StockAlertOptions { CheckIntervalSeconds = 1, WarningMarginPercent = 500, CooldownMinutes = -1, ShoppingListMarginPercent = 101 };

        // Act / Assert
        options.GetEffectiveCheckInterval().Should().Be(TimeSpan.FromSeconds(60));
        options.GetEffectiveWarningMarginPercent().Should().Be(20);
        options.GetEffectiveCooldown().Should().Be(TimeSpan.FromMinutes(30));
        options.GetEffectiveShoppingListMarginPercent().Should().Be(10);
    }

    [Fact]
    public void Given_ValidOptions_When_Reading_Then_TheyAreKept()
    {
        // Arrange
        var options = new StockAlertOptions { CheckIntervalSeconds = 10, WarningMarginPercent = 0, CooldownMinutes = 0, ShoppingListMarginPercent = 100 };

        // Act / Assert
        options.GetEffectiveCheckInterval().Should().Be(TimeSpan.FromSeconds(10));
        options.GetEffectiveWarningMarginPercent().Should().Be(0);
        options.GetEffectiveCooldown().Should().Be(TimeSpan.Zero);
        options.GetEffectiveShoppingListMarginPercent().Should().Be(100);
    }

    // ---- SignalR notifier ----

    [Fact]
    public async Task Given_Changes_When_Notifying_Then_EachIsSentToTheKitchenGroupAndAFailureDoesNotStopTheOthers()
    {
        // Arrange
        var hub = new FakeHubContext();
        var notifier = new SignalRStockAlertNotifier(hub, NullLogger<SignalRStockAlertNotifier>.Instance);
        var potato = new StockAlertChangeDto(Ingredient.Potato, StockLevel.Critical, StockLevel.Ok, 0, 10, 10, false, _clock.UtcNow);
        var rice = potato with { Ingredient = Ingredient.Rice };
        hub.FailFor = potato;

        // Act
        await notifier.NotifyAsync([potato, rice]);

        // Assert
        hub.Calls.Should().Equal((StockAlertHub.Group, StockAlertHub.StockAlertChangedMethod, (object)rice));
    }

    // ---- Test doubles ----

    /// <summary>The test FakeTimeProvider has no timers: this one ticks every 10 ms instead of the configured interval.</summary>
    private sealed class FastTimerTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            System.CreateTimer(callback, state, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10));
    }

    private sealed class FailingDemand : IStockDemandService
    {
        public DateOnly NextForecastDay() => Tomorrow;

        public Task<Result<StockDemand>> GetDemandAsync(DateOnly date) =>
            Task.FromResult(Result.Failure<StockDemand>(new Error("InvalidStockDemandDate", "bad date")));
    }

    private sealed class FailingEvaluator : IStockAlertEvaluator
    {
        public Task<Result<(StockAlertsResponse Response, IReadOnlyList<IngredientRisk> Risks)>> EvaluateAsync() =>
            Task.FromResult(Result.Failure<(StockAlertsResponse, IReadOnlyList<IngredientRisk>)>(new Error("Boom", "boom")));
    }

    private sealed class RecordingStockAlertNotifier : IStockAlertNotifier
    {
        public List<StockAlertChangeDto> Sent { get; } = [];

        public Task NotifyAsync(IReadOnlyList<StockAlertChangeDto> changes, CancellationToken cancellationToken = default)
        {
            Sent.AddRange(changes);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHubContext : IHubContext<StockAlertHub>
    {
        private readonly FakeClients _clients;

        public FakeHubContext() => _clients = new FakeClients(this);

        public object? FailFor { get; set; }
        public List<(string Group, string Method, object Arg)> Calls { get; } = [];

        public IHubClients Clients => _clients;
        public IGroupManager Groups => throw new NotSupportedException();

        private sealed class FakeClients(FakeHubContext owner) : IHubClients
        {
            public IClientProxy Group(string groupName) => new Proxy(owner, groupName);
            public IClientProxy All => throw new NotSupportedException();
            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
            public IClientProxy Client(string connectionId) => throw new NotSupportedException();
            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
            public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
            public IClientProxy User(string userId) => throw new NotSupportedException();
            public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
        }

        private sealed class Proxy(FakeHubContext owner, string group) : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                if (Equals(args[0], owner.FailFor))
                {
                    throw new InvalidOperationException("connection lost");
                }

                owner.Calls.Add((group, method, args[0]!));
                return Task.CompletedTask;
            }
        }
    }
}

/// <summary>Stock fake with prices, for the shopping list (the shared FakeStockRepository has no price setter).</summary>
public sealed class PricedStockRepository : IStockRepository
{
    private readonly Dictionary<Ingredient, int> _stocks = [];
    private readonly Dictionary<Ingredient, decimal> _prices = [];

    public void SetStock(Ingredient ingredient, int quantity) => _stocks[ingredient] = quantity;

    public void SetPrice(Ingredient ingredient, decimal price) => _prices[ingredient] = price;

    public Task<IReadOnlyDictionary<Ingredient, int>> GetAllStocksAsync() =>
        Task.FromResult<IReadOnlyDictionary<Ingredient, int>>(new Dictionary<Ingredient, int>(_stocks));

    public Task SetStockAsync(Ingredient ingredient, int quantity) => throw new NotSupportedException();

    public Task AddStockAsync(Ingredient ingredient, int quantity) => throw new NotSupportedException();

    public Task<Result> DeductStocksAsync(IReadOnlyDictionary<Ingredient, int> requiredStocks) => throw new NotSupportedException();

    public Task<IReadOnlyDictionary<Ingredient, decimal>> GetAllPricesAsync() =>
        Task.FromResult<IReadOnlyDictionary<Ingredient, decimal>>(new Dictionary<Ingredient, decimal>(_prices));
}

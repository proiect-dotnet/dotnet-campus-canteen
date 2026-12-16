using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class CreateOrderHandlerTests
{
    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakeStudentRepository _studentRepo = new();
    private readonly FakeMenuItemRepository _menuItemRepo = new();
    private readonly FakeStockRepository _stockRepo = new();
    private readonly FakePaymentRepository _paymentRepo = new();
    private readonly dotnet_campus_canteen.Infrastructure.Payments.FakePaymentProvider _paymentProvider = new();

    private CreateOrderHandler CreateHandler(int? maxCapacity = null, FakeTimeProvider? tp = null)
    {
        IOptionsSnapshot<PickupWindowOptions>? options = maxCapacity.HasValue
            ? TestOptionsSnapshot<PickupWindowOptions>.Create(new PickupWindowOptions { MaxOrdersPerWindow = maxCapacity.Value })
            : null;

        // Default to before-cutoff so existing tests are unaffected by time-of-day
        var timeProvider = tp ?? FakeTimeProvider.BeforeCutoff();

        return new CreateOrderHandler(
            _orderRepo,
            _studentRepo,
            _menuItemRepo,
            _stockRepo,
            _paymentRepo,
            _paymentProvider,
            NullLogger<CreateOrderHandler>.Instance,
            timeProvider,
            options,
            clock: TestCanteenClock.Over(timeProvider));
    }

    private (Student student, MenuItem item) SeedStudentAndMenuItem()
    {
        var student = Student.Create(Guid.NewGuid(), "Alice", "Smith", "1234567890").Value;
        _studentRepo.Students.Add(student);

        var item = MenuItem.Create(Guid.NewGuid(), new Price(10m, Currency.USD), "Burger", "http://img", "Tasty", [Ingredient.BeefPatty]).Value;
        _menuItemRepo.Items.Add(item);
        _stockRepo.SetStock(Ingredient.BeefPatty, 100);

        return (student, item);
    }

    private void SeedOrdersInWindow(PickupWindow window, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.USD)).Value;
            var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
            _orderRepo.Orders.Add(order);
        }
    }

    [Fact]
    public async Task Given_TimeAfter10_When_PlacingOrder_Then_FailsWithOrdersClosedForToday()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var clock = FakeTimeProvider.AfterCutoff();
        var handler = CreateHandler(tp: clock);

        // Pickup later the SAME day as the (fake) clock, so the same-day cutoff rule applies.
        // Deriving from the clock (not real UtcNow) keeps the test deterministic regardless of
        // when it runs — the real-UtcNow version failed whenever the suite ran after ~22:00 UTC.
        var baseTime = clock.GetUtcNow().Date.AddHours(12);
        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(baseTime, baseTime.AddMinutes(15)),
            null, null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrdersClosedForToday");
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(100); // stock unchanged
    }

    [Fact]
    public async Task Given_TimeBefore10_When_PlacingOrder_Then_Succeeds()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler(tp: FakeTimeProvider.BeforeCutoff());

        var baseTime = DateTime.UtcNow.AddHours(2);
        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(baseTime, baseTime.AddMinutes(15)),
            null, null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_WindowWith20Orders_When_CreatingOrder_Then_ReturnsPickupWindowCrowdedAndSuggestsClosestAvailableWindow()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler();

        var baseTime = DateTime.UtcNow.AddHours(2);
        var requestedWindow = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        SeedOrdersInWindow(requestedWindow, 20);

        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(requestedWindow.Start, requestedWindow.End),
            null,
            null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PickupWindowCrowded");
        result.Error.Message.Should().Contain("Pickup window is too crowded");
        result.Error.Message.Should().Contain("Closest available pickup window is");

        var expectedSuggestedStart = requestedWindow.Start.AddMinutes(15);
        result.Error.Message.Should().Contain(expectedSuggestedStart.ToString("s"));
    }

    [Fact]
    public async Task Given_WindowWith20Orders_When_CreatingOrder_Then_DoesNotDeductStock()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler();

        var baseTime = DateTime.UtcNow.AddHours(2);
        var requestedWindow = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        SeedOrdersInWindow(requestedWindow, 20);

        var initialStock = _stockRepo.GetStock(Ingredient.BeefPatty);

        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(requestedWindow.Start, requestedWindow.End),
            null,
            null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(initialStock);
    }

    [Fact]
    public async Task Given_WindowWithFewerThan20Orders_When_CreatingOrder_Then_SucceedsAndDeductsStock()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler();

        var baseTime = DateTime.UtcNow.AddHours(2);
        var requestedWindow = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        SeedOrdersInWindow(requestedWindow, 19);

        var initialStock = _stockRepo.GetStock(Ingredient.BeefPatty);

        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(requestedWindow.Start, requestedWindow.End),
            null,
            null,
            [new CreateOrderLineRequest(item.Id, 2, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(initialStock - 2);
        _orderRepo.Orders.Should().HaveCount(20);
    }

    [Fact]
    public async Task Given_CustomCapacityConfigured_When_ReachingCustomLimit_Then_ReturnsPickupWindowCrowded()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler(maxCapacity: 15);

        var baseTime = DateTime.UtcNow.AddHours(2);
        var requestedWindow = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        SeedOrdersInWindow(requestedWindow, 15);

        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(requestedWindow.Start, requestedWindow.End),
            null,
            null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PickupWindowCrowded");
    }

    [Fact]
    public async Task Given_InsufficientStock_When_CreatingOrder_Then_FailsWithInsufficientStockAndLeavesStockUnchanged()
    {
        // Arrange
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler();

        // Set stock of BeefPatty to 0
        _stockRepo.SetStock(Ingredient.BeefPatty, 0);

        var baseTime = DateTime.UtcNow.AddHours(2);
        var requestedWindow = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(requestedWindow.Start, requestedWindow.End),
            null,
            null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InsufficientStock");
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(0);
        _orderRepo.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_StudentWith3RecentNoShows_When_CreatingOrder_Then_FailsWithStudentSuspendedDueToNoShowsAndLeavesStockUnchanged()
    {
        // Arrange
        var clock = FakeTimeProvider.BeforeCutoff();
        var now = clock.GetUtcNow();
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler(tp: clock);

        for (int i = 1; i <= 3; i++)
        {
            var pastStart = now.UtcDateTime.AddDays(-i);
            var window = PickupWindow.Create(pastStart, pastStart.AddMinutes(15)).Value;
            var line = OrderLine.Create(Guid.NewGuid(), item.Id, 1, item.Price).Value;
            var pastOrder = Order.Create(Guid.NewGuid(), student.Id, window, [line]).Value;
            pastOrder.MarkNoShow(now.AddDays(-i));
            _orderRepo.Orders.Add(pastOrder);
        }

        var pickupStart = now.UtcDateTime.AddHours(2);
        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(pickupStart, pickupStart.AddMinutes(15)),
            null, null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("StudentSuspendedDueToNoShows");
        result.Error.Message.Should().Contain(now.AddDays(-1).AddDays(7).ToString("O"));
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(100);
        _orderRepo.Orders.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_StudentWith3NoShowsWhen8DaysElapsed_When_CreatingOrder_Then_Succeeds()
    {
        // Arrange
        var clock = FakeTimeProvider.BeforeCutoff();
        var now = clock.GetUtcNow();
        var (student, item) = SeedStudentAndMenuItem();
        var handler = CreateHandler(tp: clock);

        for (int i = 8; i <= 10; i++)
        {
            var pastStart = now.UtcDateTime.AddDays(-i);
            var window = PickupWindow.Create(pastStart, pastStart.AddMinutes(15)).Value;
            var line = OrderLine.Create(Guid.NewGuid(), item.Id, 1, item.Price).Value;
            var pastOrder = Order.Create(Guid.NewGuid(), student.Id, window, [line]).Value;
            pastOrder.MarkNoShow(now.AddDays(-i));
            _orderRepo.Orders.Add(pastOrder);
        }

        var pickupStart = now.UtcDateTime.AddHours(2);
        var command = new CreateOrderCommand(
            student.Id,
            new CreateOrderPickupWindowRequest(pickupStart, pickupStart.AddMinutes(15)),
            null, null,
            [new CreateOrderLineRequest(item.Id, 1, null)]);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(99);
        _orderRepo.Orders.Should().HaveCount(4);
    }
}

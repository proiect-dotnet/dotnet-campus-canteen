using FluentAssertions;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

public sealed class OrderTests
{
    [Fact]
    public void Given_ValidLine_When_CreatingOrder_Then_ReturnsPlacedOrderWithTotal()
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 2, new Price(4m, Currency.EUR)).Value;
        var window = PickupWindow.Create(DateTime.Today.AddHours(11), DateTime.Today.AddHours(11).AddMinutes(15)).Value;

        var result = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrderStatus.Placed);
        result.Value.Total.Should().Be(new Price(8m, Currency.EUR));
    }

    [Fact]
    public void Given_OrderWithLines_When_ReadingTotal_Then_KeepsLineCurrency()
    {
        // An order's Total reports the currency of its lines, not the RON fallback.
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 3, new Price(5m, Currency.RON)).Value;

        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), AWindow(), [line]).Value;

        order.Total.Should().Be(new Price(15m, Currency.RON));
    }

    [Fact]
    public void Given_OrderWithoutLines_When_ReadingTotal_Then_FallsBackToRon()
    {
        // Order.Create requires at least one line, so the empty-lines Total branch is not
        // reachable through the public factory. We reach it via the private parameterless
        // constructor (the same one EF Core uses to materialize entities), which runs the
        // field initializer for the empty line list, to pin the RON-first fallback:
        // an order with no lines reports a zero total in RON, the canonical currency.
        var order = (Order)Activator.CreateInstance(typeof(Order), nonPublic: true)!;

        order.Total.Should().Be(new Price(0m, Currency.RON));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Given_NonPositiveQuantity_When_CreatingLine_Then_ReturnsQuantityFailure(int quantity)
    {
        var result = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), quantity, new Price(1m, Currency.EUR));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderLineQuantity");
    }

    [Fact]
    public void Given_InvalidWindowDuration_When_CreatingWindow_Then_ReturnsWindowFailure()
    {
        var start = DateTime.Today.AddHours(11);

        var result = PickupWindow.Create(start, start.AddMinutes(10));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidPickupWindow");
    }

    [Fact]
    public void Given_EndBeforeStart_When_CreatingWindow_Then_ReturnsWindowFailure()
    {
        var start = DateTime.Today.AddHours(11);

        var result = PickupWindow.Create(start, start.AddMinutes(-1));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidPickupWindow");
    }

    [Fact]
    public void Given_EmptyLines_When_CreatingOrder_Then_ReturnsOrderFailure()
    {
        var window = PickupWindow.Create(DateTime.Today.AddHours(11), DateTime.Today.AddHours(11).AddMinutes(15)).Value;

        var result = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, []);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrder");
    }

    [Fact]
    public void Given_DuplicateMenuItems_When_CreatingOrder_Then_ReturnsOrderFailure()
    {
        var menuItemId = Guid.NewGuid();
        var first = OrderLine.Create(Guid.NewGuid(), menuItemId, 1, new Price(1m, Currency.EUR)).Value;
        var second = OrderLine.Create(Guid.NewGuid(), menuItemId, 1, new Price(1m, Currency.EUR)).Value;
        var window = PickupWindow.Create(DateTime.Today.AddHours(11), DateTime.Today.AddHours(11).AddMinutes(15)).Value;

        var result = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [first, second]);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrder");
    }

    [Fact]
    public void Given_EmptyStudentId_When_CreatingOrder_Then_ReturnsOrderFailure()
    {
        var result = Order.Create(Guid.NewGuid(), Guid.Empty, AWindow(), [ALine()]);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrder");
    }

    [Fact]
    public void Given_MismatchedCurrencies_When_CreatingOrder_Then_ReturnsOrderFailure()
    {
        var first = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(1m, Currency.EUR)).Value;
        var second = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(1m, Currency.USD)).Value;

        var result = Order.Create(Guid.NewGuid(), Guid.NewGuid(), AWindow(), [first, second]);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrder");
    }

    [Fact]
    public void Given_PlacedOrder_When_Cancelling_Then_StatusBecomesCancelled()
    {
        var order = APlacedOrder();

        var result = order.Cancel();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void Given_CancelledOrder_When_CancellingAgain_Then_ReturnsTransitionFailure()
    {
        var order = APlacedOrder();
        order.Cancel();

        var result = order.Cancel();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkingCooking_Then_StatusBecomesCooking()
    {
        var order = APlacedOrder();

        var result = order.MarkCooking();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public void Given_CookingOrder_When_Cancelling_Then_ReturnsTransitionFailure()
    {
        var order = APlacedOrder();
        order.MarkCooking();

        var result = order.Cancel();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        result.Error.Message.Should().Contain("Cooking");
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public void Given_CookingOrder_When_MarkingReady_Then_StatusBecomesReady()
    {
        var order = APlacedOrder();
        order.MarkCooking();

        var result = order.MarkReady();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public void Given_ReadyOrder_When_Cancelling_Then_ReturnsTransitionFailure()
    {
        var order = APlacedOrder();
        order.MarkCooking();
        order.MarkReady();

        var result = order.Cancel();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public void Given_CookingOrder_When_MarkingPickedUp_Then_StatusBecomesPickedUp()
    {
        var order = APlacedOrder();
        order.MarkCooking();

        var result = order.MarkPickedUp();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public void Given_ReadyOrder_When_MarkingPickedUp_Then_StatusBecomesPickedUp()
    {
        var order = APlacedOrder();
        order.MarkCooking();
        order.MarkReady();

        var result = order.MarkPickedUp();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkingReadyDirectly_Then_ReturnsTransitionFailure()
    {
        var order = APlacedOrder();

        var result = order.MarkReady();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkingPickedUp_Then_StatusBecomesPickedUp()
    {
        var order = APlacedOrder();

        var result = order.MarkPickedUp();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkingNoShow_Then_StatusBecomesNoShow()
    {
        var order = APlacedOrder();

        var result = order.MarkNoShow();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public void Given_PickedUpOrder_When_MarkingNoShow_Then_ReturnsTransitionFailure()
    {
        var order = APlacedOrder();
        order.MarkPickedUp();

        var result = order.MarkNoShow();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
    }

    private static Order APlacedOrder()
    {
        return Order.Create(Guid.NewGuid(), Guid.NewGuid(), AWindow(), [ALine()]).Value;
    }

    private static OrderLine ALine() =>
        OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(1m, Currency.EUR)).Value;

    private static PickupWindow AWindow() =>
        PickupWindow.Create(DateTime.Today.AddHours(11), DateTime.Today.AddHours(11).AddMinutes(15)).Value;
}

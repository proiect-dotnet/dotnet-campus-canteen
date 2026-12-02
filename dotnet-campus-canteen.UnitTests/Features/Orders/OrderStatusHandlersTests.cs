using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;
using dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;
using dotnet_campus_canteen.Features.Orders.MarkOrderReady;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using static dotnet_campus_canteen.Tests.Features.Orders.ReadyTimeTestData;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class MarkOrderReadyHandlerTests
{
    private readonly FakeOrderRepository _repo = new();
    private readonly FakeOrderStatusNotifier _notifier = new();

    private MarkOrderReadyHandler Handler() =>
        new(_repo, NullLogger<MarkOrderReadyHandler>.Instance, _notifier, new FakeTimeProvider(Noon));

    [Fact]
    public async Task Given_CookingOrder_When_MarkingReady_Then_ReturnsReady()
    {
        // Arrange
        var order = ACookingOrder();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new MarkOrderReadyCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrderStatus.Ready);
        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public async Task Given_PlacedOrder_When_MarkingReady_Then_ReturnsInvalidTransitionAndStaysPlaced()
    {
        // Arrange
        var order = APlacedOrder();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new MarkOrderReadyCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_UnknownOrderId_When_MarkingReady_Then_ReturnsOrderNotFound()
    {
        // Act
        var result = await Handler().HandleAsync(new MarkOrderReadyCommand(Guid.Parse("00000000-0000-0000-0000-000000000099")));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }
}

public sealed class MarkOrderPickedUpHandlerTests
{
    private readonly FakeOrderRepository _repo = new();
    private readonly FakeOrderStatusNotifier _notifier = new();

    private MarkOrderPickedUpHandler Handler(FakeTimeProvider? tp = null) =>
        new(_repo, NullLogger<MarkOrderPickedUpHandler>.Instance, tp ?? FakeTimeProvider.AfterCutoffForPickup(), _notifier);

    [Fact]
    public async Task Given_AlmostReadyOrder_When_MarkingPickedUpAfter10_Then_ReturnsPickedUp()
    {
        // Arrange
        var order = ACookingOrder();
        order.MarkAlmostReady();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new MarkOrderPickedUpCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrderStatus.PickedUp);
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public async Task Given_AlmostReadyOrder_When_MarkingPickedUpBefore10_Then_ReturnsPickupNotYetAllowed()
    {
        // Arrange
        var order = ACookingOrder();
        order.MarkAlmostReady();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler(FakeTimeProvider.BeforeCutoff()).HandleAsync(new MarkOrderPickedUpCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PickupNotYetAllowed");
    }

    [Fact]
    public async Task Given_CancelledOrder_When_MarkingPickedUpAfter10_Then_ReturnsInvalidTransitionAndStaysCancelled()
    {
        // Arrange
        var order = APlacedOrder();
        order.Cancel();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new MarkOrderPickedUpCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Cancelled);
    }
}

public sealed class MarkOrderNoShowHandlerTests
{
    private readonly FakeOrderRepository _repo = new();
    private readonly FakeOrderStatusNotifier _notifier = new();

    private MarkOrderNoShowHandler Handler() =>
        new(_repo, NullLogger<MarkOrderNoShowHandler>.Instance, _notifier);

    [Fact]
    public async Task Given_ReadyOrder_When_MarkingNoShow_Then_ReturnsNoShow()
    {
        // Arrange
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new MarkOrderNoShowCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrderStatus.NoShow);
        order.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_PickedUpOrder_When_MarkingNoShow_Then_ReturnsInvalidTransitionAndStaysPickedUp()
    {
        // Arrange
        var order = ACookingOrder();
        order.MarkPickedUp();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new MarkOrderNoShowCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.PickedUp);
    }
}

public sealed class GetOrderReadyTimeHandlerTests
{
    private readonly FakeOrderRepository _repo = new();

    private GetOrderReadyTimeHandler Handler() => new(_repo, NullLogger<GetOrderReadyTimeHandler>.Instance);

    [Fact]
    public async Task Given_ConfirmedOrder_When_GettingReadyTime_Then_ReturnsStatusAndIntervalWithoutChangingOrder()
    {
        // Arrange
        var order = ACookingOrder(readyFromMinutes: 10);
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new GetOrderReadyTimeQuery(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new GetOrderReadyTimeResponse(order.Id, OrderStatus.Cooking, Noon, Noon.AddMinutes(10), Noon.AddMinutes(14)));
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_UnknownOrderId_When_GettingReadyTime_Then_ReturnsOrderNotFound()
    {
        // Act
        var result = await Handler().HandleAsync(new GetOrderReadyTimeQuery(Guid.Parse("00000000-0000-0000-0000-000000000099")));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }
}

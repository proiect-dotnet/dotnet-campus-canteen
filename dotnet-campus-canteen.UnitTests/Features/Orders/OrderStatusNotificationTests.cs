using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.ConfirmOrder;
using dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;
using dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;
using dotnet_campus_canteen.Features.Orders.MarkOrderReady;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using static dotnet_campus_canteen.Tests.Features.Orders.ReadyTimeTestData;

namespace dotnet_campus_canteen.Tests.Features.Orders;

/// <summary>
/// Cross-cutting behavior for every single-order status transition handler: on a
/// successful persisted transition the owning student is notified exactly once; when
/// the repository update fails no notification is sent; and a throwing notifier never
/// fails the command (the transition is already committed).
/// </summary>
public sealed class OrderStatusNotificationTests
{
    private readonly FakeOrderRepository _repo = new();
    private readonly FakeOrderStatusNotifier _notifier = new();

    // --- MarkOrderReady -----------------------------------------------------

    private MarkOrderReadyHandler ReadyHandler() =>
        new(_repo, NullLogger<MarkOrderReadyHandler>.Instance, _notifier, new FakeTimeProvider(Noon));

    [Fact]
    public async Task Given_CookingOrder_When_MarkedReady_Then_NotifiesOwningStudentOnce()
    {
        var order = ACookingOrder();
        _repo.Orders.Add(order);

        var result = await ReadyHandler().HandleAsync(new MarkOrderReadyCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        _notifier.Notifications.Should().ContainSingle();
        var sent = _notifier.Notifications[0];
        sent.OrderId.Should().Be(order.Id);
        sent.StudentId.Should().Be(order.StudentId);
        sent.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public async Task Given_UpdateFails_When_MarkedReady_Then_DoesNotNotify()
    {
        var order = ACookingOrder();
        _repo.Orders.Add(order);
        _repo.UpdateResult = Result.Failure(new Error("DbError", "update failed"));

        var result = await ReadyHandler().HandleAsync(new MarkOrderReadyCommand(order.Id));

        result.IsFailure.Should().BeTrue();
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NotifierThrows_When_MarkedReady_Then_CommandStillSucceeds()
    {
        var order = ACookingOrder();
        _repo.Orders.Add(order);
        _notifier.ThrowOnNotify = true;

        var result = await ReadyHandler().HandleAsync(new MarkOrderReadyCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Ready);
    }

    // --- MarkOrderPickedUp --------------------------------------------------

    private MarkOrderPickedUpHandler PickedUpHandler() =>
        new(_repo, NullLogger<MarkOrderPickedUpHandler>.Instance, FakeTimeProvider.AfterCutoffForPickup(), _notifier);

    [Fact]
    public async Task Given_ReadyOrder_When_MarkedPickedUp_Then_NotifiesOnce()
    {
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);

        var result = await PickedUpHandler().HandleAsync(new MarkOrderPickedUpCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        _notifier.Notifications.Should().ContainSingle()
            .Which.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public async Task Given_UpdateFails_When_MarkedPickedUp_Then_DoesNotNotify()
    {
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);
        _repo.UpdateResult = Result.Failure(new Error("DbError", "update failed"));

        var result = await PickedUpHandler().HandleAsync(new MarkOrderPickedUpCommand(order.Id));

        result.IsFailure.Should().BeTrue();
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NotifierThrows_When_MarkedPickedUp_Then_CommandStillSucceeds()
    {
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);
        _notifier.ThrowOnNotify = true;

        var result = await PickedUpHandler().HandleAsync(new MarkOrderPickedUpCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    // --- MarkOrderNoShow ----------------------------------------------------

    private MarkOrderNoShowHandler NoShowHandler() =>
        new(_repo, NullLogger<MarkOrderNoShowHandler>.Instance, _notifier);

    [Fact]
    public async Task Given_ReadyOrder_When_MarkedNoShow_Then_NotifiesOnce()
    {
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);

        var result = await NoShowHandler().HandleAsync(new MarkOrderNoShowCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        _notifier.Notifications.Should().ContainSingle()
            .Which.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_UpdateFails_When_MarkedNoShow_Then_DoesNotNotify()
    {
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);
        _repo.UpdateResult = Result.Failure(new Error("DbError", "update failed"));

        var result = await NoShowHandler().HandleAsync(new MarkOrderNoShowCommand(order.Id));

        result.IsFailure.Should().BeTrue();
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NotifierThrows_When_MarkedNoShow_Then_CommandStillSucceeds()
    {
        var order = ACookingOrder();
        order.MarkReady();
        _repo.Orders.Add(order);
        _notifier.ThrowOnNotify = true;

        var result = await NoShowHandler().HandleAsync(new MarkOrderNoShowCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.NoShow);
    }

    // --- ConfirmOrder -------------------------------------------------------

    private ConfirmOrderHandler ConfirmHandler(FakeMenuItemRepository menuRepo)
    {
        var estimator = new FakeReadyTimeEstimator { Result = new ReadyTimeEstimate(8, 12) };
        return new ConfirmOrderHandler(_repo, menuRepo, estimator, new FakeTimeProvider(Noon), NullLogger<ConfirmOrderHandler>.Instance, _notifier);
    }

    [Fact]
    public async Task Given_PlacedOrder_When_Confirmed_Then_NotifiesCookingOnce()
    {
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(Burger);
        var order = APlacedOrder();
        _repo.Orders.Add(order);

        var result = await ConfirmHandler(menuRepo).HandleAsync(new ConfirmOrderCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        _notifier.Notifications.Should().ContainSingle()
            .Which.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_UpdateFails_When_Confirmed_Then_DoesNotNotify()
    {
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(Burger);
        var order = APlacedOrder();
        _repo.Orders.Add(order);
        _repo.UpdateResult = Result.Failure(new Error("DbError", "update failed"));

        var result = await ConfirmHandler(menuRepo).HandleAsync(new ConfirmOrderCommand(order.Id));

        result.IsFailure.Should().BeTrue();
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NotifierThrows_When_Confirmed_Then_CommandStillSucceeds()
    {
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(Burger);
        var order = APlacedOrder();
        _repo.Orders.Add(order);
        _notifier.ThrowOnNotify = true;

        var result = await ConfirmHandler(menuRepo).HandleAsync(new ConfirmOrderCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    // --- CancelOrder --------------------------------------------------------

    private CancelOrderHandler CancelHandler(FakeMenuItemRepository menuRepo, FakeStockRepository stockRepo) =>
        new(_repo, menuRepo, stockRepo, NullLogger<CancelOrderHandler>.Instance, FakeTimeProvider.BeforeCutoff(), _notifier);

    [Fact]
    public async Task Given_PlacedOrder_When_Cancelled_Then_NotifiesCancelledOnce()
    {
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(Burger);
        var stockRepo = new FakeStockRepository();
        var order = APlacedOrder();
        _repo.Orders.Add(order);

        var result = await CancelHandler(menuRepo, stockRepo).HandleAsync(new CancelOrderCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        _notifier.Notifications.Should().ContainSingle()
            .Which.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Given_UpdateFails_When_Cancelled_Then_DoesNotNotify()
    {
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(Burger);
        var stockRepo = new FakeStockRepository();
        var order = APlacedOrder();
        _repo.Orders.Add(order);
        _repo.UpdateResult = Result.Failure(new Error("DbError", "update failed"));

        var result = await CancelHandler(menuRepo, stockRepo).HandleAsync(new CancelOrderCommand(order.Id));

        result.IsFailure.Should().BeTrue();
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NotifierThrows_When_Cancelled_Then_CommandStillSucceeds()
    {
        var menuRepo = new FakeMenuItemRepository();
        menuRepo.Items.Add(Burger);
        var stockRepo = new FakeStockRepository();
        var order = APlacedOrder();
        _repo.Orders.Add(order);
        _notifier.ThrowOnNotify = true;

        var result = await CancelHandler(menuRepo, stockRepo).HandleAsync(new CancelOrderCommand(order.Id));

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
    }
}

using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Payments;

public sealed class ConfirmPaymentHandlerTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakePaymentRepository _paymentRepo = new();
    private readonly ConfirmPaymentHandler _handler;

    public ConfirmPaymentHandlerTests()
    {
        _handler = new ConfirmPaymentHandler(_orderRepo, _paymentRepo, new FakeTimeProvider(Noon), NullLogger<ConfirmPaymentHandler>.Instance);
    }

    private (Order order, Payment payment) SeedAwaitingPaymentCardOrder()
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(10m, Currency.RON)).Value;
        var window = PickupWindow.Create(Noon.UtcDateTime.AddHours(1), Noon.UtcDateTime.AddHours(1).AddMinutes(15)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], PaymentMethod.Card).Value;
        var payment = Payment.CreateForCard(Guid.NewGuid(), order.Id, 1000, Currency.RON, Noon).Value;
        payment.AttachProviderReference("fake_pi_123", Noon);
        _orderRepo.Orders.Add(order);
        _paymentRepo.Payments.Add(payment);
        return (order, payment);
    }

    [Fact]
    public async Task Given_AwaitingPaymentCardOrder_When_Confirming_Then_OrderPlacedAndPaymentSucceeded()
    {
        // Arrange
        var (order, payment) = SeedAwaitingPaymentCardOrder();
        order.Status.Should().Be(OrderStatus.AwaitingPayment);

        // Act
        var result = await _handler.HandleAsync(new ConfirmPaymentCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OrderStatus.Should().Be(OrderStatus.Placed);
        result.Value.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
        order.Status.Should().Be(OrderStatus.Placed);
        payment.Status.Should().Be(PaymentStatus.Succeeded);
    }

    [Fact]
    public async Task Given_MatchingProviderReference_When_Confirming_Then_Succeeds()
    {
        // Arrange
        var (order, _) = SeedAwaitingPaymentCardOrder();

        // Act
        var result = await _handler.HandleAsync(new ConfirmPaymentCommand(order.Id, "fake_pi_123"));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OrderStatus.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_MismatchedProviderReference_When_Confirming_Then_FailsAndLeavesOrderAwaiting()
    {
        // Arrange
        var (order, payment) = SeedAwaitingPaymentCardOrder();

        // Act
        var result = await _handler.HandleAsync(new ConfirmPaymentCommand(order.Id, "wrong_ref"));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PaymentReferenceMismatch");
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        payment.Status.Should().Be(PaymentStatus.Pending);
    }

    [Fact]
    public async Task Given_UnknownOrder_When_Confirming_Then_ReturnsOrderNotFound()
    {
        // Act
        var result = await _handler.HandleAsync(new ConfirmPaymentCommand(Guid.NewGuid()));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }

    [Fact]
    public async Task Given_PlacedCashOrder_When_Confirming_Then_FailsWithInvalidTransition()
    {
        // Arrange: a cash order is created Placed, never AwaitingPayment.
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(10m, Currency.RON)).Value;
        var window = PickupWindow.Create(Noon.UtcDateTime.AddHours(1), Noon.UtcDateTime.AddHours(1).AddMinutes(15)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], PaymentMethod.Cash).Value;
        var payment = Payment.CreateForCash(Guid.NewGuid(), order.Id, 1000, Currency.RON, Noon).Value;
        _orderRepo.Orders.Add(order);
        _paymentRepo.Payments.Add(payment);

        // Act
        var result = await _handler.HandleAsync(new ConfirmPaymentCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Placed);
    }
}

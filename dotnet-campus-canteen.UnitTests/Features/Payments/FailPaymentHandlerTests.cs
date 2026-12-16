using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Features.Payments.FailPayment;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Payments;

public sealed class FailPaymentHandlerTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakePaymentRepository _paymentRepo = new();
    private readonly FakeMenuItemRepository _menuItemRepo = new();
    private readonly FakeStockRepository _stockRepo = new();
    private readonly FailPaymentHandler _handler;

    public FailPaymentHandlerTests()
    {
        _handler = new FailPaymentHandler(_orderRepo, _paymentRepo, _menuItemRepo, _stockRepo, new FakeTimeProvider(Noon), NullLogger<FailPaymentHandler>.Instance);
    }

    // A card order for 2 burgers (Bun + BeefPatty each) reserves 2 of each at submission. The
    // fake stock starts at those reserved levels so restock must return them to startingStock.
    private (Order order, Payment payment, MenuItem item) SeedAwaitingPaymentCardOrder(int startingBun = 2, int startingPatty = 2)
    {
        var item = MenuItem.Create(Guid.NewGuid(), new Price(10m, Currency.RON), "Burger", "http://img", "Tasty", [Ingredient.Bun, Ingredient.BeefPatty]).Value;
        _menuItemRepo.Items.Add(item);
        _stockRepo.SetStock(Ingredient.Bun, startingBun);
        _stockRepo.SetStock(Ingredient.BeefPatty, startingPatty);

        var line = OrderLine.Create(Guid.NewGuid(), item.Id, 2, item.Price).Value;
        var window = PickupWindow.Create(Noon.UtcDateTime.AddHours(1), Noon.UtcDateTime.AddHours(1).AddMinutes(15)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], PaymentMethod.Card).Value;
        var payment = Payment.CreateForCard(Guid.NewGuid(), order.Id, 2000, Currency.RON, Noon).Value;
        payment.AttachProviderReference("fake_pi_abc", Noon);
        _orderRepo.Orders.Add(order);
        _paymentRepo.Payments.Add(payment);
        return (order, payment, item);
    }

    [Fact]
    public async Task Given_AwaitingPaymentCardOrder_When_PaymentFails_Then_OrderCancelledAndStockRestoredAndPaymentFailed()
    {
        // Arrange: stock currently reflects the reserved (deducted) levels: 0 each after a
        // deduction of 2. Starting from 0, restock must bring Bun and BeefPatty back to 2.
        var (order, payment, _) = SeedAwaitingPaymentCardOrder(startingBun: 0, startingPatty: 0);

        // Act
        var result = await _handler.HandleAsync(new FailPaymentCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OrderStatus.Should().Be(OrderStatus.Cancelled);
        result.Value.PaymentStatus.Should().Be(PaymentStatus.Failed);
        order.Status.Should().Be(OrderStatus.Cancelled);
        payment.Status.Should().Be(PaymentStatus.Failed);
        _stockRepo.GetStock(Ingredient.Bun).Should().Be(2);
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(2);
    }

    [Fact]
    public async Task Given_Expiry_When_Failing_Then_PaymentCanceled()
    {
        // Arrange
        var (order, payment, _) = SeedAwaitingPaymentCardOrder(startingBun: 0, startingPatty: 0);

        // Act
        var result = await _handler.HandleAsync(new FailPaymentCommand(order.Id, Expired: true));

        // Assert
        result.IsSuccess.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Canceled);
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Given_RestockExactlyReservedSet_When_Failing_Then_DoesNotOverRestock()
    {
        // Arrange: removing one ingredient on the line reduces what was reserved and restocked.
        var item = MenuItem.Create(Guid.NewGuid(), new Price(10m, Currency.RON), "Burger", "http://img", "Tasty", [Ingredient.Bun, Ingredient.BeefPatty]).Value;
        _menuItemRepo.Items.Add(item);
        _stockRepo.SetStock(Ingredient.Bun, 0);
        _stockRepo.SetStock(Ingredient.BeefPatty, 0);

        var line = OrderLine.Create(Guid.NewGuid(), item.Id, 2, item.Price, [Ingredient.BeefPatty]).Value;
        var window = PickupWindow.Create(Noon.UtcDateTime.AddHours(1), Noon.UtcDateTime.AddHours(1).AddMinutes(15)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], PaymentMethod.Card).Value;
        var payment = Payment.CreateForCard(Guid.NewGuid(), order.Id, 2000, Currency.RON, Noon).Value;
        _orderRepo.Orders.Add(order);
        _paymentRepo.Payments.Add(payment);

        // Act
        var result = await _handler.HandleAsync(new FailPaymentCommand(order.Id));

        // Assert: only Bun (2) was reserved; BeefPatty was removed so it is not restocked.
        result.IsSuccess.Should().BeTrue();
        _stockRepo.GetStock(Ingredient.Bun).Should().Be(2);
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownOrder_When_Failing_Then_ReturnsOrderNotFound()
    {
        // Act
        var result = await _handler.HandleAsync(new FailPaymentCommand(Guid.NewGuid()));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }
}

using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderResponse(
    Guid Id,
    Guid StudentId,
    OrderPickupWindowDto PickupWindow,
    OrderStatus Status,
    IReadOnlyList<OrderLineDto> Lines,
    OrderPriceDto Total,
    // Echo the method back so the client knows how the order was created.
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    // For a card order these carry the provider reference and the client secret the client uses
    // to complete payment. Both are null for a cash order (no provider involved), and the client
    // secret is null even for a card order when the active provider auto-confirms (the fake
    // provider), since there is nothing for a browser SDK to complete.
    string? PaymentReference = null,
    string? PaymentClientSecret = null,
    // Loyalty redemption outcome: the RON discount applied and points spent, both 0 when no reward
    // was redeemed. Total above stays the full subtotal; the student is charged Total - DiscountAmount.
    decimal DiscountAmount = 0m,
    long PointsRedeemed = 0);

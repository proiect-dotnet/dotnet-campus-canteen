using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderCommand(
    Guid StudentId,
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    IReadOnlyCollection<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens = false,
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    // Optional loyalty reward code redeemed at checkout. Null/empty means no redemption. The
    // discount is applied to the subtotal and the points are debited atomically with order creation.
    string? RewardCode = null);

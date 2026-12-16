using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderRequest(
    Guid StudentId,
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    List<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens = false,
    // Optional so existing clients/tests keep working: an omitted PaymentMethod means a cash
    // order, which is placed immediately exactly as before.
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    // Optional loyalty reward code to redeem at checkout. Omitted/null means no redemption.
    string? RewardCode = null);

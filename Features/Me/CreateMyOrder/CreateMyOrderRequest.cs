using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Features.Me.CreateMyOrder;

/// <summary>Same body as POST /orders, without StudentId: the student comes from the token.</summary>
public record CreateMyOrderRequest(
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    List<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens = false,
    // Optional so existing clients/tests keep working: an omitted PaymentMethod means a cash
    // order, placed immediately exactly as before. Travels as a numeric enum (Cash=0, Card=1),
    // matching POST /api/v1/orders (there is no global JsonStringEnumConverter on the pipeline).
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    // Optional loyalty reward code to redeem at checkout. Omitted/null means no redemption.
    string? RewardCode = null);

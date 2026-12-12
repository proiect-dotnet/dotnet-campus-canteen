using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Features.Me.CreateMyOrder;

/// <summary>Same body as POST /orders, without StudentId: the student comes from the token.</summary>
public record CreateMyOrderRequest(
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    List<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens = false);

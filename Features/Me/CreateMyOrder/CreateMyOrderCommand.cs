using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Features.Me.CreateMyOrder;

public record CreateMyOrderCommand(
    string UserId,
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    IReadOnlyCollection<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens);

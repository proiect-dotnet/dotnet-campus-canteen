namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderRequest(
    Guid StudentId,
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    List<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens = false);

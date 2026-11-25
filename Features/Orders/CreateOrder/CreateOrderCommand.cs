namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderCommand(
    Guid StudentId,
    CreateOrderPickupWindowRequest? PickupWindow,
    DateTime? Start,
    DateTime? End,
    IReadOnlyCollection<CreateOrderLineRequest>? Lines,
    bool AcknowledgeAllergens = false);

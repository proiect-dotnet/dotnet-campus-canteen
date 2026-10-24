namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderLineRequest(Guid MenuItemId, int Quantity);

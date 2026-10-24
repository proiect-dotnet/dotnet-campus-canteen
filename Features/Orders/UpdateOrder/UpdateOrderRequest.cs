using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.UpdateOrder;

public record UpdateOrderRequest(OrderStatus Status);

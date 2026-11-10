using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.GetOrderStatus;

public record GetOrderStatusResponse(
    Guid Id,
    OrderStatus Status,
    OrderPickupWindowDto PickupWindow,
    DateTimeOffset? EstimatedReadyFrom,
    DateTimeOffset? EstimatedReadyTo);

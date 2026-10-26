using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public record CreateOrderResponse(
    Guid Id,
    Guid StudentId,
    OrderPickupWindowDto PickupWindow,
    OrderStatus Status,
    IReadOnlyList<OrderLineDto> Lines,
    OrderPriceDto Total);

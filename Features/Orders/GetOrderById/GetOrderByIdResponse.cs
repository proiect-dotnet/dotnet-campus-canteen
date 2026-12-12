using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.GetOrders;

namespace dotnet_campus_canteen.Features.Orders.GetOrderById;

public record GetOrderByIdResponse(
    Guid Id,
    Guid StudentId,
    OrderPickupWindowDto PickupWindow,
    OrderStatus Status,
    IReadOnlyList<OrderLineDto> Lines,
    OrderPriceDto Total,
    bool HasFeedback = false,
    OrderFeedbackSummaryDto? Feedback = null);

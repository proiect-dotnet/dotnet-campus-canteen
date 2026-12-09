using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.GetOrders;

public record OrderFeedbackSummaryDto(
    Guid Id,
    int Score,
    string? Comment,
    DateTimeOffset CreatedAt);

public record GetOrdersResponse(
    Guid Id,
    Guid StudentId,
    OrderPickupWindowDto PickupWindow,
    OrderStatus Status,
    IReadOnlyList<OrderLineDto> Lines,
    OrderPriceDto Total,
    bool HasFeedback = false,
    OrderFeedbackSummaryDto? Feedback = null);

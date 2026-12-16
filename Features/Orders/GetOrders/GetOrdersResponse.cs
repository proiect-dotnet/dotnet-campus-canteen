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
    // Numeric enum on the wire (Cash=0, Card=1) so the UI can distinguish cash vs card after a
    // refresh. Defaulted and additive to stay backward compatible with existing clients.
    PaymentMethod PaymentMethod = PaymentMethod.Cash,
    bool HasFeedback = false,
    OrderFeedbackSummaryDto? Feedback = null);

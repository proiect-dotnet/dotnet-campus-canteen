using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.ConfirmOrder;

public record ConfirmOrderResponse(
    Guid Id,
    OrderStatus Status,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? EstimatedReadyFrom,
    DateTimeOffset? EstimatedReadyTo);

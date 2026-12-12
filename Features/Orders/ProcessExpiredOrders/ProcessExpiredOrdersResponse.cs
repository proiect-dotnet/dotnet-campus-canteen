namespace dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;

public record ProcessExpiredOrdersResponse(DateTimeOffset ProcessedAt, IReadOnlyList<Guid> MarkedOrderIds);

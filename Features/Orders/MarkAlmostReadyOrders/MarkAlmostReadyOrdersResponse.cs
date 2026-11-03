namespace dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;

public record MarkAlmostReadyOrdersResponse(DateTimeOffset CheckedAt, IReadOnlyList<Guid> MarkedOrderIds);

using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;

public record MarkOrderNoShowResponse(Guid Id, OrderStatus Status);

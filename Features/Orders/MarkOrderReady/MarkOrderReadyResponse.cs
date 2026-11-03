using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderReady;

public record MarkOrderReadyResponse(Guid Id, OrderStatus Status);

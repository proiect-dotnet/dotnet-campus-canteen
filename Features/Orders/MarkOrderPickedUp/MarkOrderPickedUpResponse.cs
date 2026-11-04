using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;

public record MarkOrderPickedUpResponse(Guid Id, OrderStatus Status);

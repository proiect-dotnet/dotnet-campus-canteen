namespace dotnet_campus_canteen.Features.Me.CancelMyOrder;

public record CancelMyOrderCommand(string UserId, Guid Id);

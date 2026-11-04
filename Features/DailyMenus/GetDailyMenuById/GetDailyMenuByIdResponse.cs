namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;

public record class GetDailyMenuByIdResponse(Guid Id, DateOnly MenuDate, IReadOnlyList<Guid> MenuItemIds);

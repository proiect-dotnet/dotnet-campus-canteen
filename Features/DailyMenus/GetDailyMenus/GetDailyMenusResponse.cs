namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;

public record class GetDailyMenusResponse(Guid Id, DateOnly MenuDate, IReadOnlyList<Guid> MenuItemIds);

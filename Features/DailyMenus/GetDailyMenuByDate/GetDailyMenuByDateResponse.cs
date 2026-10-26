namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;

public record class GetDailyMenuByDateResponse(Guid Id, DateOnly MenuDate, IReadOnlyList<Guid> MenuItemIds);

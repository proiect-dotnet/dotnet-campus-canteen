namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public record class UpdateDailyMenuResponse(Guid Id, DateOnly MenuDate, IReadOnlyList<Guid> MenuItemIds);

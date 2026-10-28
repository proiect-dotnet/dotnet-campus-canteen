namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public record UpdateDailyMenuCommand(Guid Id, DateOnly MenuDate, DateOnly Date);

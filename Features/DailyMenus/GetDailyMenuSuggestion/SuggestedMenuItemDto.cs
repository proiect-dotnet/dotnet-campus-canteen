namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;

public record SuggestedMenuItemDto(Guid MenuItemId, string Name, int PredictedPortions, string Reason);

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;

public record GetDailyMenuSuggestionQuery(DateOnly? Date, int? Size);

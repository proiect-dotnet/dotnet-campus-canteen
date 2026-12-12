namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;

public record GetDailyMenuSuggestionResponse(DateOnly Date, int Size, IReadOnlyList<SuggestedMenuItemDto> Items);

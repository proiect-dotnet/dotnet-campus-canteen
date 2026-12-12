namespace dotnet_campus_canteen.Domain.MenuSuggestions;

public record DailyMenuSuggestion(DateOnly Date, IReadOnlyList<SuggestedMenuItem> Items);

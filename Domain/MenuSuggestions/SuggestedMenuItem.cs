namespace dotnet_campus_canteen.Domain.MenuSuggestions;

public record SuggestedMenuItem(Guid MenuItemId, string Name, int PredictedPortions, string Reason);

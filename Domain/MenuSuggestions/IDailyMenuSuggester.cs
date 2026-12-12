namespace dotnet_campus_canteen.Domain.MenuSuggestions;

// Only suggests: an implementation never creates or changes a DailyMenu and never changes the stock.
public interface IDailyMenuSuggester
{
  DailyMenuSuggestion Suggest(DailyMenuSuggestionInput input);
}

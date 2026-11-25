using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.MenuSuggestions;

// DaysAhead is 1 for tomorrow: the forecast point of Date is the DaysAhead-th one.
public record DailyMenuSuggestionInput(
  DateOnly Date,
  int DaysAhead,
  int Size,
  IReadOnlyCollection<MenuItem> MenuItems,
  IReadOnlyDictionary<Ingredient, int> Stock,
  IReadOnlyCollection<Guid> PreviousDayMenuItemIds);

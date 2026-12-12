using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.MenuSuggestions;

// PredictedPortions comes from the demand forecast, PreparationMinutes from the ready-time estimator.
public record MenuItemCandidate(MenuItem MenuItem, int PredictedPortions, double PreparationMinutes);

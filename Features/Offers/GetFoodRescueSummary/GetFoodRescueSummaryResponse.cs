namespace dotnet_campus_canteen.Features.Offers.GetFoodRescueSummary;

public record GetFoodRescueSummaryResponse(
  DateOnly Date,
  int NoShowPortions,
  int SavedPortions,
  int PickedUpPortions,
  int WastedPortions,
  int SavedPercent);

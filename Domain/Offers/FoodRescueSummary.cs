namespace dotnet_campus_canteen.Domain.Offers;

/// <summary>Portions from uncollected orders on one pickup day: how many were rescued and how many were thrown away.</summary>
public record FoodRescueSummary(
  DateOnly Date,
  int NoShowPortions,
  int SavedPortions,
  int PickedUpPortions,
  int WastedPortions,
  int SavedPercent);

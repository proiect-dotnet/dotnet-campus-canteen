namespace dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;

public record PickupWindowLoadDto(
  DateTime WindowStart,
  DateTime WindowEnd,
  int BookedCount,
  int MaxCapacity,
  int RemainingSpots,
  int LoadPercent,
  bool IsFull,
  bool IsAvailable,
  string? UnavailableReason,
  bool IsRecommended);

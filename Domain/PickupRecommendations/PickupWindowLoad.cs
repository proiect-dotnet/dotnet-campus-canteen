namespace dotnet_campus_canteen.Domain.PickupRecommendations;

public record PickupWindowLoad(
  DateTime WindowStart,
  DateTime WindowEnd,
  int BookedCount,
  int MaxCapacity,
  int RemainingSpots,
  int LoadPercent,
  bool IsFull,
  PickupWindowUnavailableReason? UnavailableReason,
  bool IsRecommended)
{
  public bool IsAvailable => UnavailableReason is null;
}

namespace dotnet_campus_canteen.Features.DailyMenus.GetPickupWindows;

public record PickupWindowCapacityDto(
  DateTime WindowStart,
  DateTime WindowEnd,
  int BookedCount,
  int MaxCapacity,
  int RemainingSpots,
  bool IsFull);

namespace dotnet_campus_canteen.Domain.Orders;

public record PickupWindowCapacity(
  DateTime WindowStart,
  DateTime WindowEnd,
  int BookedCount,
  int MaxCapacity,
  int RemainingSpots,
  bool IsFull);

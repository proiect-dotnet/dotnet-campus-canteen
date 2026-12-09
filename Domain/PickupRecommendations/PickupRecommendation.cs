namespace dotnet_campus_canteen.Domain.PickupRecommendations;

public record PickupRecommendation(
  IReadOnlyList<PickupWindowLoad> Windows,
  PickupWindowLoad? Recommended,
  string Reason);

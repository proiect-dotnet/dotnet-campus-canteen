namespace dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;

public record GetPickupRecommendationResponse(
  DateOnly Date,
  double EstimatedPreparationMinutes,
  DateTime EarliestReadyAt,
  IReadOnlyList<PickupWindowLoadDto> Windows,
  PickupWindowLoadDto? Recommended,
  string Reason);

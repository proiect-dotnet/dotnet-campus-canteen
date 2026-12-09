namespace dotnet_campus_canteen.Domain.PickupRecommendations;

public enum PickupWindowUnavailableReason
{
  /// <summary>The window already started (or ended).</summary>
  Past,

  /// <summary>The order could not be cooked before the window starts.</summary>
  NotReadyInTime,

  /// <summary>The window reached its capacity.</summary>
  Full
}

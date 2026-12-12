using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders;

public class PickupWindowOptions
{
  public const string SectionName = "PickupWindow";
  public const int MinConfigurableOrdersPerWindow = 15;
  public const int MaxConfigurableOrdersPerWindow = 25;

  public int MaxOrdersPerWindow { get; set; } = PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;

  /// <summary>
  /// Returns the configured limit when within [15, 25], or the domain default (20) otherwise.
  /// </summary>
  public int GetEffectiveMaxOrdersPerWindow() =>
      MaxOrdersPerWindow is >= MinConfigurableOrdersPerWindow and <= MaxConfigurableOrdersPerWindow
          ? MaxOrdersPerWindow
          : PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;
}

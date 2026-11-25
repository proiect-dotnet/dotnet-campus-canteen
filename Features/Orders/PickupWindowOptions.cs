using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders;

public class PickupWindowOptions
{
  public const string SectionName = "PickupWindow";

  public int MaxOrdersPerWindow { get; set; } = PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;
}

namespace dotnet_campus_canteen.Features.Orders;

public class OrdersOptions
{
  public const string SectionName = "Orders";

  /// <summary>Hour of day (0-23) at which same-day ordering closes.</summary>
  public int OrderCutoffHour { get; set; } = 10;

  /// <summary>Minute of hour (0-59) at which same-day ordering closes.</summary>
  public int OrderCutoffMinute { get; set; } = 0;
}

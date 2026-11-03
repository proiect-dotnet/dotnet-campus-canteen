namespace dotnet_campus_canteen.Features.Orders;

public class ReadyTimeOptions
{
  public const string SectionName = "ReadyTime";
  
  public int AlmostReadyThresholdMinutes { get; set; } = 3;
  
  public bool BackgroundCheckEnabled { get; set; } = true;

  public int BackgroundCheckIntervalSeconds { get; set; } = 30;
}

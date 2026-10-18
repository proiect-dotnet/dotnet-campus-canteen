namespace dotnet_campus_canteen.Domain.Orders;

public record PickupWindow
{
  public DateTime Start { get; init; }

  public DateTime End { get; init; }

  public PickupWindow(DateTime start, DateTime end)
  {
    if (end <= start)
    {
      throw new InvalidPickupWindowException($"Can't set PickupWindow.End to a time before or equal to Start | Provided Start: {start}, End: {end}");
    }

    if (end - start != TimeSpan.FromMinutes(15))
    {
      throw new InvalidPickupWindowException($"Can't set PickupWindow duration to anything other than 15 minutes | Provided Duration: {end - start}");
    }

    Start = start;
    End = end;
  }
}

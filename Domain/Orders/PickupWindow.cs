using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Orders;

public record PickupWindow
{
  public DateTime Start { get; init; }

  public DateTime End { get; init; }

  private PickupWindow(DateTime start, DateTime end)
  {
    Start = start;
    End = end;
  }

  public static Result<PickupWindow> Create(DateTime start, DateTime end)
  {
    if (end <= start)
    {
      return Result.Failure<PickupWindow>(new Error(
        "InvalidPickupWindow",
        $"Can't set PickupWindow.End to a time before or equal to Start | Provided Start: {start}, End: {end}"));
    }

    if (end - start != TimeSpan.FromMinutes(PickupWindowAvailabilityService.WindowDurationMinutes))
    {
      return Result.Failure<PickupWindow>(new Error(
        "InvalidPickupWindow",
        $"Can't set PickupWindow duration to anything other than {PickupWindowAvailabilityService.WindowDurationMinutes} minutes | Provided Duration: {end - start}"));
    }

    return Result.Success(new PickupWindow(start, end));
  }
}

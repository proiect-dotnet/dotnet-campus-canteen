using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Forecasting;

public static class ForecastHorizon
{
  public const int MinDays = 1;
  public const int MaxDays = 14;
  public const int DefaultDays = 7;

  public static Result Validate(int days)
  {
    if (days < MinDays || days > MaxDays)
    {
      return Result.Failure(new Error("InvalidForecastHorizon", $"Forecast horizon must be between {MinDays} and {MaxDays} days | Provided Days: {days}"));
    }

    return Result.Success();
  }
}

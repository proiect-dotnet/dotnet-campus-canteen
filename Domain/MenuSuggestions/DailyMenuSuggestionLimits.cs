using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Domain.MenuSuggestions;

public static class DailyMenuSuggestionLimits
{
  public const int MinSize = 1;
  public const int MaxSize = 20;
  public const int DefaultSize = 5;

  public static Result ValidateSize(int size)
  {
    if (size < MinSize || size > MaxSize)
    {
      return Result.Failure(new Error("InvalidSuggestionSize", $"Suggestion size must be between {MinSize} and {MaxSize} menu items | Provided Size: {size}"));
    }

    return Result.Success();
  }

  // The order history ends today, so the forecast (and the suggestion) can cover tomorrow up to the forecast horizon.
  public static Result ValidateDate(DateOnly date, DateOnly today)
  {
    var daysAhead = date.DayNumber - today.DayNumber;
    if (daysAhead < ForecastHorizon.MinDays || daysAhead > ForecastHorizon.MaxDays)
    {
      var first = DateOnly.FromDayNumber(today.DayNumber + ForecastHorizon.MinDays);
      var last = DateOnly.FromDayNumber(today.DayNumber + ForecastHorizon.MaxDays);
      return Result.Failure(new Error("InvalidSuggestionDate", $"Suggestion date must be between {first:yyyy-MM-dd} and {last:yyyy-MM-dd} | Provided Date: {date:yyyy-MM-dd}"));
    }

    return Result.Success();
  }
}

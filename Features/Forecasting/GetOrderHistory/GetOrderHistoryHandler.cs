using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Forecasting.GetOrderHistory;

/// <summary>
/// Returns the last days of the same history that GetOrderForecast trains on, so a chart can
/// draw "past" and "forecast" on one time axis. The forecast starts the day after the last history day.
/// </summary>
public class GetOrderHistoryHandler : IQueryHandler<GetOrderHistoryQuery, IReadOnlyList<GetOrderHistoryResponse>>
{
  public const int DefaultDays = 28;
  public const int MaxDays = 365;

  private readonly IOrderHistoryProvider _historyProvider;
  private readonly ILogger<GetOrderHistoryHandler> _logger;

  public GetOrderHistoryHandler(IOrderHistoryProvider historyProvider, ILogger<GetOrderHistoryHandler> logger)
  {
    _historyProvider = historyProvider;
    _logger = logger;
  }

  public Task<Result<IReadOnlyList<GetOrderHistoryResponse>>> HandleAsync(GetOrderHistoryQuery query)
  {
    var days = query.Days ?? DefaultDays;
    _logger.LogInformation("Fetching the last {Days} days of order history", days);
    if (days < 1 || days > MaxDays)
    {
      var error = new Error("InvalidHistoryLength", $"History length must be between 1 and {MaxDays} days");
      _logger.LogWarning("Invalid history length {Days}: {Message}", days, error.Message);
      return Task.FromResult(Result.Failure<IReadOnlyList<GetOrderHistoryResponse>>(error));
    }

    IReadOnlyList<GetOrderHistoryResponse> response = _historyProvider.GetDailyOrderCounts()
      .TakeLast(days)
      .Select(h => new GetOrderHistoryResponse(h.Date, h.Orders))
      .ToList();
    return Task.FromResult(Result.Success(response));
  }
}

using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;

public class GetOrderForecastHandler : IQueryHandler<GetOrderForecastQuery, IReadOnlyList<GetOrderForecastResponse>>
{
  private readonly IOrderHistoryProvider _historyProvider;
  private readonly IDemandForecaster _forecaster;
  private readonly ILogger<GetOrderForecastHandler> _logger;

  public GetOrderForecastHandler(IOrderHistoryProvider historyProvider, IDemandForecaster forecaster, ILogger<GetOrderForecastHandler> logger)
  {
    _historyProvider = historyProvider;
    _forecaster = forecaster;
    _logger = logger;
  }

  public Task<Result<IReadOnlyList<GetOrderForecastResponse>>> HandleAsync(GetOrderForecastQuery query)
  {
    var days = query.Days ?? ForecastHorizon.DefaultDays;
    _logger.LogInformation("Forecasting orders for the next {Days} days", days);

    var validation = ForecastHorizon.Validate(days);
    if (validation.IsFailure)
    {
      _logger.LogWarning("Invalid forecast horizon {Days}: {Message}", days, validation.Error!.Message);
      return Task.FromResult(Result.Failure<IReadOnlyList<GetOrderForecastResponse>>(validation.Error!));
    }

    var history = _historyProvider.GetDailyOrderCounts();
    var predictions = _forecaster.ForecastWithInterval(history.Select(h => h.Orders).ToList(), days);
    var lastDay = history[^1].Date;

    IReadOnlyList<GetOrderForecastResponse> response = predictions
      .Select((point, i) => new GetOrderForecastResponse(lastDay.AddDays(i + 1), point.Predicted, point.LowerBound, point.UpperBound))
      .ToList();

    _logger.LogInformation("Successfully forecast {Total} orders over the next {Days} days", predictions.Sum(p => p.Predicted), days);
    return Task.FromResult(Result.Success(response));
  }
}

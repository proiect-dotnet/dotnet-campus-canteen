namespace dotnet_campus_canteen.Domain.Forecasting;

public interface IDemandForecaster
{
  int MinHistoryDays { get; }
  IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon);
  IReadOnlyList<ForecastPoint> ForecastWithInterval(IReadOnlyList<int> history, int horizon);
}

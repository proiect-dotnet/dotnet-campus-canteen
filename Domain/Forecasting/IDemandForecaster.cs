namespace dotnet_campus_canteen.Domain.Forecasting;

public interface IDemandForecaster
{
  IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon);
}

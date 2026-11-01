namespace dotnet_campus_canteen.Domain.Forecasting;

public interface IOrderHistoryProvider
{
  IReadOnlyList<DailyOrderCount> GetDailyOrderCounts();
}

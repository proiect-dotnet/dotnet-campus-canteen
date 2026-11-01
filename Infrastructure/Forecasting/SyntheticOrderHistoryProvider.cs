using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public class SyntheticOrderHistoryProvider : IOrderHistoryProvider
{
  private readonly TimeProvider _timeProvider;

  public SyntheticOrderHistoryProvider(TimeProvider timeProvider)
  {
    _timeProvider = timeProvider;
  }

  public IReadOnlyList<DailyOrderCount> GetDailyOrderCounts()
  {
    var today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
    return SyntheticOrderHistoryGenerator.Generate(today);
  }
}

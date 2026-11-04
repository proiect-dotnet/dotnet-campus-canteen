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
    return SyntheticOrderHistoryGenerator.Generate(Today());
  }

  public IReadOnlyList<MenuItemSalesHistory> GetDailySalesByMenuItem(IReadOnlyCollection<Guid> menuItemIds)
  {
    return SyntheticOrderHistoryGenerator.GenerateByMenuItem(menuItemIds, Today());
  }

  private DateOnly Today()
  {
    return DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
  }
}

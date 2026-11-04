using dotnet_campus_canteen.Domain.Forecasting;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public static class ForecastingExtensions
{
  public static IServiceCollection AddForecasting(this IServiceCollection services)
  {
    services.TryAddSingleton(TimeProvider.System);
    services.AddSingleton<IOrderHistoryProvider, SyntheticOrderHistoryProvider>();
    services.AddSingleton<IDemandForecaster>(_ => new SsaDemandForecaster());
    services.AddSingleton<IMenuItemDemandForecaster, MenuItemDemandForecaster>();

    return services;
  }
}

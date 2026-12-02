using dotnet_campus_canteen.Domain.Forecasting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public static class ForecastingExtensions
{
  public static IServiceCollection AddForecasting(this IServiceCollection services)
  {
    services.TryAddSingleton(TimeProvider.System);
    services.AddSingleton<IOrderHistoryProvider, SyntheticOrderHistoryProvider>();

    // The active IDemandForecaster is the SSA model wrapped so an ML.NET failure
    // (e.g. native MKL/FftUtils load failure on arm64 macOS) degrades to the baseline
    // forecaster instead of surfacing a 500. MenuItemDemandForecaster consumes this, so
    // the per-product forecasts inherit the same resilience.
    services.AddSingleton<IDemandForecaster>(sp =>
      new ResilientDemandForecaster(
        new SsaDemandForecaster(),
        sp.GetRequiredService<ILogger<ResilientDemandForecaster>>()));
    services.AddSingleton<IMenuItemDemandForecaster, MenuItemDemandForecaster>();

    return services;
  }
}

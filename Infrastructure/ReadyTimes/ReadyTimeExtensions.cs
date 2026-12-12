using dotnet_campus_canteen.Domain.ReadyTimes;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace dotnet_campus_canteen.Infrastructure.ReadyTimes;

public static class ReadyTimeExtensions
{
  public static IServiceCollection AddReadyTimeEstimation(this IServiceCollection services)
  {
    services.TryAddSingleton(TimeProvider.System);

    // The active estimator is resilient: it lazily builds the SDCA (ML) estimator and,
    // if ML.NET cannot initialize or a prediction throws, permanently falls back to the
    // non-ML heuristic. Construction never touches ML.NET, so startup/DI cannot fail
    // because of missing native libraries.
    services.AddSingleton<IReadyTimeEstimator>(sp =>
      new ResilientReadyTimeEstimator(
        primaryFactory: () => new SdcaReadyTimeEstimator(sp.GetRequiredService<ILogger<SdcaReadyTimeEstimator>>()),
        fallback: new HeuristicReadyTimeEstimator(),
        logger: sp.GetRequiredService<ILogger<ResilientReadyTimeEstimator>>()));

    return services;
  }
}

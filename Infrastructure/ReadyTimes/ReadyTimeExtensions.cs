using dotnet_campus_canteen.Domain.ReadyTimes;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dotnet_campus_canteen.Infrastructure.ReadyTimes;

public static class ReadyTimeExtensions
{
  public static IServiceCollection AddReadyTimeEstimation(this IServiceCollection services)
  {
    services.TryAddSingleton(TimeProvider.System);
    services.AddSingleton<IReadyTimeEstimator>(sp =>
      new SdcaReadyTimeEstimator(sp.GetRequiredService<ILogger<SdcaReadyTimeEstimator>>()));

    return services;
  }
}

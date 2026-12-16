using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

public static class ExchangeRateExtensions
{
  /// <summary>
  /// Registers the exchange-rate options, the named HttpClient for Frankfurter (short
  /// timeout), the provider, the rate store, and the scoped currency converter. The refresh
  /// background service self-disables via ExchangeRate:RefreshEnabled (off in Testing), so it
  /// is registered unconditionally in Program.cs and simply no-ops when turned off.
  /// </summary>
  public static IServiceCollection AddExchangeRates(this IServiceCollection services, IConfiguration configuration)
  {
    services.TryAddSingleton(TimeProvider.System);

    services.Configure<ExchangeRateOptions>(configuration.GetSection(ExchangeRateOptions.SectionName));

    services.AddHttpClient(FrankfurterExchangeRateProvider.HttpClientName, client =>
    {
      client.BaseAddress = new Uri("https://api.frankfurter.dev/");
      // Short timeout: the app must never block on or require the network.
      client.Timeout = TimeSpan.FromSeconds(10);
    });

    services.AddScoped<IExchangeRateProvider, FrankfurterExchangeRateProvider>();
    services.AddScoped<IExchangeRateStore, EfExchangeRateStore>();
    services.AddScoped<ICurrencyConverter, CachedRateCurrencyConverter>();

    return services;
  }
}

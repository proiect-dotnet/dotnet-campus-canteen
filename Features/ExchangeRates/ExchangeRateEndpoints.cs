using dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;

namespace dotnet_campus_canteen.Features.ExchangeRates;

public static class ExchangeRateEndpoints
{
  public static void MapExchangeRateEndpoints(this IEndpointRouteBuilder app)
  {
    // Public, read-only display data (like menu items and the daily menu); no auth.
    var group = app.MapGroup("/api/v1/exchange-rate");
    GetExchangeRateEndpoint.Map(group);
  }
}

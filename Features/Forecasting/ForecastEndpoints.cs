using dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;
using dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;

namespace dotnet_campus_canteen.Features.Forecasting;

public static class ForecastEndpoints
{
  public static void MapForecastEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/v1/forecast");

    GetOrderForecastEndpoint.Map(group);
    GetStockNeedsEndpoint.Map(group);
  }
}

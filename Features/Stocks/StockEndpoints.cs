using dotnet_campus_canteen.Features.Stocks.GetStocks;
using dotnet_campus_canteen.Features.Stocks.UpdateStockCount;

namespace dotnet_campus_canteen.Features.Stocks;

public static class StockEndpoints
{
  public static void MapStockEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/v1/stocks");

    UpdateStockCountEndpoint.Map(group);
    GetStocksEndpoint.Map(group);
  }
}

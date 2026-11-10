using dotnet_campus_canteen.Features.DailyMenus;
using dotnet_campus_canteen.Features.Forecasting;
using dotnet_campus_canteen.Features.Kitchen;
using dotnet_campus_canteen.Features.MenuItems;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Reports;
using dotnet_campus_canteen.Features.Stocks;
using dotnet_campus_canteen.Features.Students;

namespace dotnet_campus_canteen.Features;

public static class EndpointExtensions
{
  public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
  {
    app.MapMenuItemEndpoints();
    app.MapDailyMenuEndpoints();
    app.MapStudentEndpoints();
    app.MapOrdersEndpoints();
    app.MapKitchenEndpoints();
    app.MapStockEndpoints();
    app.MapForecastEndpoints();
    app.MapReportsEndpoints();

    return app;
  }

  public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
  {
    return app.MapEndpoints();
  }
}

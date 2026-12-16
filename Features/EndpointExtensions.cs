using dotnet_campus_canteen.Features.Admin.Settings;
using dotnet_campus_canteen.Features.DailyMenus;
using dotnet_campus_canteen.Features.ExchangeRates;
using dotnet_campus_canteen.Features.Forecasting;
using dotnet_campus_canteen.Features.Kitchen;
using dotnet_campus_canteen.Features.MenuItems;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Payments;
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
    app.MapPaymentsEndpoints();
    app.MapStockEndpoints();
    app.MapForecastEndpoints();
    app.MapReportsEndpoints();
    app.MapAccountFeatureEndpoints();
    app.MapOfferEndpoints();
    app.MapPickupRecommendationEndpoints();
    app.MapFeedbackEndpoints();
    app.MapStockAlertEndpoints();
    app.MapAdminSettingsEndpoints();
    app.MapExchangeRateEndpoints();

    return app;
  }
}

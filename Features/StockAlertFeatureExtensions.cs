using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.StockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.CheckStockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.GetShoppingList;
using dotnet_campus_canteen.Features.StockAlerts.GetStockAlerts;
using dotnet_campus_canteen.Features.StockAlerts.Realtime;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features;

/// <summary>
/// Live stock alerts and the shopping list, kept in one place so existing files only gain one call each
/// (HandlerExtensions and EndpointExtensions):
///   GET  /api/v2/kitchen/stock-alerts          KitchenStaff (admin included)
///   POST /api/v2/kitchen/stock-alerts/check    KitchenStaff
///   GET  /api/v2/kitchen/shopping-list         KitchenStaff
///   GET  /api/v2/kitchen/shopping-list/csv     KitchenStaff
///   SignalR hub /hubs/stock                    KitchenStaff (students are refused)
/// </summary>
public static class StockAlertFeatureExtensions
{
  public static IServiceCollection AddStockAlertFeatures(this IServiceCollection services)
  {
    services.AddOptions<StockAlertOptions>().BindConfiguration(StockAlertOptions.SectionName);
    services.AddSignalR();
    services.AddSingleton<StockAlertState>();
    services.AddSingleton<IStockAlertNotifier, SignalRStockAlertNotifier>();
    services.AddScoped<IStockDemandService, StockDemandService>();
    services.AddScoped<IStockAlertEvaluator, StockAlertEvaluator>();

    services.AddScoped<IQueryHandler<GetStockAlertsQuery, StockAlertsResponse>, GetStockAlertsHandler>();
    services.AddScoped<ICommandHandler<CheckStockAlertsCommand, CheckStockAlertsResponse>, CheckStockAlertsHandler>();
    services.AddScoped<IQueryHandler<GetShoppingListQuery, GetShoppingListResponse>, GetShoppingListHandler>();

    // Self-disables via StockAlerts:BackgroundCheckEnabled (off in Testing), so unconditional registration is safe.
    services.AddHostedService<StockAlertBackgroundService>();
    return services;
  }

  public static IEndpointRouteBuilder MapStockAlertEndpoints(this IEndpointRouteBuilder app)
  {
    var alerts = app.MapGroup("/api/v2/kitchen/stock-alerts").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
    GetStockAlertsEndpoint.Map(alerts);
    CheckStockAlertsEndpoint.Map(alerts);

    var shopping = app.MapGroup("/api/v2/kitchen/shopping-list").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
    GetShoppingListEndpoint.Map(shopping);

    app.MapHub<StockAlertHub>(StockAlertHub.Path);
    return app;
  }
}

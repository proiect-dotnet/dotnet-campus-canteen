using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features;

/// <summary>
/// Pickup window recommendation, next to the existing GET /api/v2/menus/{date}/pickup-windows:
///   GET /api/v2/menus/{date}/pickup-windows/recommendation?menuItemIds=...   any signed-in user
/// </summary>
public static class PickupRecommendationFeatureExtensions
{
  public static IServiceCollection AddPickupRecommendationFeatures(this IServiceCollection services)
  {
    services.AddScoped<IQueryHandler<GetPickupRecommendationQuery, GetPickupRecommendationResponse>, GetPickupRecommendationHandler>();
    return services;
  }

  public static IEndpointRouteBuilder MapPickupRecommendationEndpoints(this IEndpointRouteBuilder app)
  {
    var menusV2 = app.MapGroup("/api/v2/menus").RequireAuthorization(AuthorizationPolicies.Authenticated);
    GetPickupRecommendationEndpoint.Map(menusV2);
    return app;
  }
}

using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Feedback;
using dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features;

/// <summary>
/// Per-dish rating insights built from order feedback, kept in one place so existing files only gain one
/// call each (HandlerExtensions and EndpointExtensions):
///   GET /api/v2/kitchen/feedback/menuitems   KitchenStaff (admin included)
/// The same service also fills the optional SmoothedRating / EnoughRatings fields of the menu responses
/// and gives the menu suggestion its (optional) rating factor.
/// </summary>
public static class FeedbackFeatureExtensions
{
  public static IServiceCollection AddFeedbackFeatures(this IServiceCollection services)
  {
    services.AddOptions<FeedbackInsightsOptions>().BindConfiguration(FeedbackInsightsOptions.SectionName);
    services.AddScoped<IMenuItemRatingService, MenuItemRatingService>();
    services.AddScoped<IQueryHandler<GetMenuItemRatingsQuery, GetMenuItemRatingsResponse>, GetMenuItemRatingsHandler>();
    return services;
  }

  public static IEndpointRouteBuilder MapFeedbackEndpoints(this IEndpointRouteBuilder app)
  {
    var kitchen = app.MapGroup("/api/v2/kitchen/feedback").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
    GetMenuItemRatingsEndpoint.Map(kitchen);
    return app;
  }
}

using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Offers;
using dotnet_campus_canteen.Features.Offers.ClaimOffer;
using dotnet_campus_canteen.Features.Offers.GetFoodRescueSummary;
using dotnet_campus_canteen.Features.Offers.GetKitchenOfferClaims;
using dotnet_campus_canteen.Features.Offers.GetMyOfferClaims;
using dotnet_campus_canteen.Features.Offers.GetMyOffers;
using dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features;

/// <summary>
/// Last-minute offers made from uncollected (NoShow) orders, kept in one place so existing files
/// only gain one call each (HandlerExtensions and EndpointExtensions):
///   /api/v2/me/offers, /api/v2/me/offers/{offerId}/claim, /api/v2/me/offer-claims   student
///   /api/v2/kitchen/offer-claims, /api/v2/kitchen/offer-claims/{id}/picked-up       KitchenStaff (admin included)
///   /api/v2/admin/reports/food-saved                                                Admin
/// </summary>
public static class OfferFeatureExtensions
{
  public static IServiceCollection AddOfferFeatures(this IServiceCollection services)
  {
    services.AddOptions<LastMinuteOfferOptions>().BindConfiguration(LastMinuteOfferOptions.SectionName);
    services.AddScoped<IOfferClaimRepository, SqliteOfferClaimRepository>();

    services.AddScoped<IQueryHandler<GetMyOffersQuery, IReadOnlyList<GetMyOffersResponse>>, GetMyOffersHandler>();
    services.AddScoped<ICommandHandler<ClaimOfferCommand, CreateOrderResponse>, ClaimOfferHandler>();
    services.AddScoped<IQueryHandler<GetMyOfferClaimsQuery, IReadOnlyList<OfferClaimResponse>>, GetMyOfferClaimsHandler>();
    services.AddScoped<IQueryHandler<GetKitchenOfferClaimsQuery, IReadOnlyList<GetKitchenOfferClaimsResponse>>, GetKitchenOfferClaimsHandler>();
    services.AddScoped<ICommandHandler<MarkOfferClaimPickedUpCommand, MarkOfferClaimPickedUpResponse>, MarkOfferClaimPickedUpHandler>();
    services.AddScoped<IQueryHandler<GetFoodRescueSummaryQuery, GetFoodRescueSummaryResponse>, GetFoodRescueSummaryHandler>();

    return services;
  }

  public static IEndpointRouteBuilder MapOfferEndpoints(this IEndpointRouteBuilder app)
  {
    var meStudent = app.MapGroup("/api/v2/me").RequireAuthorization(AuthorizationPolicies.StudentOnly);
    GetMyOffersEndpoint.Map(meStudent);
    ClaimOfferEndpoint.Map(meStudent);
    GetMyOfferClaimsEndpoint.Map(meStudent);

    var kitchen = app.MapGroup("/api/v2/kitchen/offer-claims").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
    GetKitchenOfferClaimsEndpoint.Map(kitchen);
    MarkOfferClaimPickedUpEndpoint.Map(kitchen);

    var adminReports = app.MapGroup("/api/v2/admin/reports").RequireAuthorization(AuthorizationPolicies.Admin);
    GetFoodRescueSummaryEndpoint.Map(adminReports);

    return app;
  }
}

using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Forecasting.GetOrderHistory;
using dotnet_campus_canteen.Features.Me.CancelMyOrder;
using dotnet_campus_canteen.Features.Me.CreateMyOrder;
using dotnet_campus_canteen.Features.Me.CreateMyProfile;
using dotnet_campus_canteen.Features.Me.GetMe;
using dotnet_campus_canteen.Features.Me.GetMyOrderById;
using dotnet_campus_canteen.Features.Me.GetMyOrderReadyTime;
using dotnet_campus_canteen.Features.Me.GetMyOrders;
using dotnet_campus_canteen.Features.Me.GetMyPenaltyStatus;
using dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;
using dotnet_campus_canteen.Features.Me.UpdateMyProfile;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Reports.GetDailyReport;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features;

/// <summary>
/// Everything the signed-in web client needs on top of the existing v2 surface, kept in one place
/// so that existing files only gain one call each (HandlerExtensions and EndpointExtensions):
///   /api/v2/me/...                            the signed-in student: profile and own orders (ID taken from the token)
///   /api/v2/admin/reports/daily               daily report, Admin only
///   /api/v2/kitchen/forecast/orders/history   history behind the demand forecast, KitchenStaff (admin included)
/// </summary>
public static class AccountFeatureExtensions
{
  public static IServiceCollection AddAccountFeatures(this IServiceCollection services)
  {
    services.AddScoped<IStudentAccountRepository, SqliteStudentAccountRepository>();

    // Me
    services.AddScoped<IQueryHandler<GetMeQuery, GetMeResponse>, GetMeHandler>();
    services.AddScoped<ICommandHandler<CreateMyProfileCommand, CreateMyProfileResponse>, CreateMyProfileHandler>();
    services.AddScoped<ICommandHandler<UpdateMyProfileCommand, UpdateMyProfileResponse>, UpdateMyProfileHandler>();
    services.AddScoped<IQueryHandler<GetMyOrdersQuery, IReadOnlyList<GetOrdersResponse>>, GetMyOrdersHandler>();
    services.AddScoped<ICommandHandler<CreateMyOrderCommand, CreateOrderResponse>, CreateMyOrderHandler>();
    services.AddScoped<IQueryHandler<GetMyOrderByIdQuery, GetOrderByIdResponse>, GetMyOrderByIdHandler>();
    services.AddScoped<IQueryHandler<GetMyOrderReadyTimeQuery, GetOrderReadyTimeResponse>, GetMyOrderReadyTimeHandler>();
    services.AddScoped<ICommandHandler<CancelMyOrderCommand, CancelOrderResponse>, CancelMyOrderHandler>();
    services.AddScoped<ICommandHandler<SubmitOrderFeedbackCommand, SubmitOrderFeedbackResponse>, SubmitOrderFeedbackHandler>();
    services.AddScoped<IQueryHandler<GetMyPenaltyStatusQuery, GetStudentPenaltyStatusResponse>, GetMyPenaltyStatusHandler>();
    services.AddScoped<IQueryHandler<Me.GetMyLoyalty.GetMyLoyaltyQuery, Me.GetMyLoyalty.GetMyLoyaltyResponse>, Me.GetMyLoyalty.GetMyLoyaltyHandler>();

    // Forecasting
    services.AddScoped<IQueryHandler<GetOrderHistoryQuery, IReadOnlyList<GetOrderHistoryResponse>>, GetOrderHistoryHandler>();

    return services;
  }

  public static IEndpointRouteBuilder MapAccountFeatureEndpoints(this IEndpointRouteBuilder app)
  {
    var me = app.MapGroup("/api/v2/me");

    // Any signed-in user may ask "who am I"; the web client routes by the roles it returns.
    var meAny = me.MapGroup("").RequireAuthorization(AuthorizationPolicies.Authenticated);
    GetMeEndpoint.Map(meAny);

    var meStudent = me.MapGroup("").RequireAuthorization(AuthorizationPolicies.StudentOnly);
    CreateMyProfileEndpoint.Map(meStudent);
    UpdateMyProfileEndpoint.Map(meStudent);
    GetMyOrdersEndpoint.Map(meStudent);
    CreateMyOrderEndpoint.Map(meStudent);
    GetMyOrderByIdEndpoint.Map(meStudent);
    GetMyOrderReadyTimeEndpoint.Map(meStudent);
    CancelMyOrderEndpoint.Map(meStudent);
    SubmitOrderFeedbackEndpoint.Map(meStudent);
    GetMyPenaltyStatusEndpoint.Map(meStudent);
    Me.GetMyLoyalty.GetMyLoyaltyEndpoint.Map(meStudent);

    var adminReports = app.MapGroup("/api/v2/admin/reports").RequireAuthorization(AuthorizationPolicies.Admin);
    GetDailyReportEndpoint.Map(adminReports);

    var forecast = app.MapGroup("/api/v2/kitchen/forecast").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
    GetOrderHistoryEndpoint.Map(forecast);

    return app;
  }
}

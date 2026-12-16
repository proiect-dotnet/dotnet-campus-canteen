using dotnet_campus_canteen.Features.Admin.Settings.GetSettings;
using dotnet_campus_canteen.Features.Admin.Settings.UpdateSettings;

namespace dotnet_campus_canteen.Features.Admin.Settings;

public static class AdminSettingsEndpoints
{
  /// <summary>
  /// Maps the runtime operational-settings admin endpoints:
  ///   GET  /api/v1/admin/settings  -> effective settings grouped by section
  ///   PUT  /api/v1/admin/settings  -> validate + persist overrides, return new effective settings
  ///
  /// Auth posture matches the existing /api/v1/admin/* endpoints (see ReportsEndpoints'
  /// /api/v1/admin/statistics), which map with NO explicit RequireAuthorization. This feature
  /// follows the same posture deliberately rather than inventing stricter auth than the repo's
  /// v1 admin surface uses. (The v2 admin surface uses AuthorizationPolicies.Admin; if/when the
  /// v1 admin group adopts a policy, apply it to this group too.)
  /// </summary>
  public static IEndpointRouteBuilder MapAdminSettingsEndpoints(this IEndpointRouteBuilder app)
  {
    var adminGroup = app.MapGroup("/api/v1/admin");
    GetSettingsEndpoint.Map(adminGroup);
    UpdateSettingsEndpoint.Map(adminGroup);

    return app;
  }
}

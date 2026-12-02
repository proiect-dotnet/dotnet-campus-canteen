using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace dotnet_campus_canteen.Infrastructure.Authentication;

public static class AuthenticationExtensions
{
  public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
  {
    var keycloak = configuration.GetSection(KeycloakOptions.SectionName).Get<KeycloakOptions>()
                   ?? new KeycloakOptions();

    services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
      .AddJwtBearer(options =>
      {
        options.Authority = keycloak.Authority;
        options.Audience = keycloak.Audience;
        options.RequireHttpsMetadata = keycloak.RequireHttpsMetadata;

        options.TokenValidationParameters = new TokenValidationParameters
        {
          ValidateIssuer = true,
          ValidIssuer = keycloak.Authority,
          ValidateAudience = true,
          ValidAudience = keycloak.Audience,
          ValidateLifetime = true,
        };
      });

    // Flatten Keycloak realm_access.roles into ClaimTypes.Role claims so that
    // role-based policies below (and [Authorize(Roles=...)]) can see them.
    services.AddSingleton<IClaimsTransformation, KeycloakRolesClaimsTransformation>();

    services.AddAuthorization(ConfigureAuthorizationPolicies);

    return services;
  }

  /// <summary>
  /// Registers the application's named authorization policies. Extracted so that
  /// the HTTP pipeline and unit tests evaluate the exact same policy definitions.
  /// No <c>FallbackPolicy</c>/<c>DefaultPolicy</c> override is set here, so
  /// endpoints remain anonymous until a policy is explicitly applied.
  /// </summary>
  public static void ConfigureAuthorizationPolicies(AuthorizationOptions options)
  {
    options.AddPolicy(AuthorizationPolicies.KitchenStaff, policy =>
      policy.RequireAuthenticatedUser().RequireRole(KeycloakRealmRoles.KitchenStaff, KeycloakRealmRoles.Admin));
    options.AddPolicy(AuthorizationPolicies.Admin, policy =>
      policy.RequireAuthenticatedUser().RequireRole(KeycloakRealmRoles.Admin));

    options.AddPolicy(AuthorizationPolicies.StudentOnly, policy =>
      policy.RequireAuthenticatedUser().RequireRole(KeycloakRealmRoles.Student));

    options.AddPolicy(AuthorizationPolicies.Authenticated, policy =>
      policy.RequireAuthenticatedUser());
  }
}

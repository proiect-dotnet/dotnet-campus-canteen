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

        // SignalR WebSocket connections cannot send an Authorization header, so the
        // JS client puts the bearer token in the `access_token` query string. Read it
        // from there, but only for requests to the order hub and the stock alert hub,
        // so normal API requests keep using the Authorization header exclusively.
        options.Events = new JwtBearerEvents
        {
          OnMessageReceived = context =>
          {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && (path.StartsWithSegments("/hubs/orders") || path.StartsWithSegments("/hubs/stock")))
            {
              context.Token = accessToken;
            }

            return Task.CompletedTask;
          },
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

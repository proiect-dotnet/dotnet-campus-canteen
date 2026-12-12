namespace dotnet_campus_canteen.Infrastructure.Authentication;

/// <summary>
/// Centralized names for the application's authorization policies so endpoints
/// can reference them without magic strings. The policies themselves are
/// registered in <see cref="AuthenticationExtensions.AddKeycloakAuthentication"/>.
/// </summary>
public static class AuthorizationPolicies
{
  /// <summary>Requires the Keycloak realm role <c>kitchen-staff</c>.</summary>
  public const string KitchenStaff = "KitchenStaff";

  /// <summary>Requires the Keycloak realm role <c>student</c>.</summary>
  public const string StudentOnly = "StudentOnly";

  /// <summary>Requires any authenticated user, regardless of realm role.</summary>
  public const string Authenticated = "Authenticated";

  /// <summary>Requires the Keycloak realm role <c>admin</c>.</summary>
  public const string Admin = "Admin";
}

/// <summary>
/// The Keycloak realm role string values, used exactly as Keycloak emits them
/// inside the <c>realm_access.roles</c> claim.
/// </summary>
public static class KeycloakRealmRoles
{
  public const string Student = "student";
  public const string KitchenStaff = "kitchen-staff";
  public const string Admin = "admin";
}

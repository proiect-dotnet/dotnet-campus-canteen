using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace dotnet_campus_canteen.Infrastructure.Authentication;

/// <summary>
/// Expands the nested Keycloak <c>realm_access.roles</c> array into individual
/// <see cref="ClaimTypes.Role"/> claims so that ASP.NET Core role-based
/// authorization (policies, <c>[Authorize(Roles = ...)]</c>, <c>RequireRole</c>)
/// can see the realm roles. By default the JWT bearer handler leaves
/// <c>realm_access</c> as a single JSON string claim and does not flatten it.
/// </summary>
public sealed class KeycloakRolesClaimsTransformation : IClaimsTransformation
{
  /// <summary>
  /// The Keycloak claim that carries realm roles, shaped like
  /// <c>{"roles":["student"]}</c>.
  /// </summary>
  public const string RealmAccessClaimType = "realm_access";

  public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
  {
    // IClaimsTransformation can run multiple times per request, so this must be
    // idempotent: only operate on the role-bearing identity and never add a
    // role claim that is already present.
    if (principal.Identity is not ClaimsIdentity identity)
    {
      return Task.FromResult(principal);
    }

    var realmAccess = principal.FindFirst(RealmAccessClaimType)?.Value;
    if (string.IsNullOrWhiteSpace(realmAccess))
    {
      return Task.FromResult(principal);
    }

    foreach (var role in ParseRealmRoles(realmAccess))
    {
      if (!identity.HasClaim(ClaimTypes.Role, role))
      {
        identity.AddClaim(new Claim(ClaimTypes.Role, role));
      }
    }

    return Task.FromResult(principal);
  }

  private static IEnumerable<string> ParseRealmRoles(string realmAccessJson)
  {
    JsonElement root;
    try
    {
      using var document = JsonDocument.Parse(realmAccessJson);
      // Clone so the value survives disposal of the JsonDocument.
      root = document.RootElement.Clone();
    }
    catch (JsonException)
    {
      // A malformed realm_access claim should not break authentication; it
      // simply yields no roles.
      yield break;
    }

    if (root.ValueKind != JsonValueKind.Object ||
        !root.TryGetProperty("roles", out var roles) ||
        roles.ValueKind != JsonValueKind.Array)
    {
      yield break;
    }

    foreach (var role in roles.EnumerateArray())
    {
      if (role.ValueKind == JsonValueKind.String)
      {
        var value = role.GetString();
        if (!string.IsNullOrWhiteSpace(value))
        {
          yield return value;
        }
      }
    }
  }
}

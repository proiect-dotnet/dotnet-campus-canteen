using System.Security.Claims;

namespace dotnet_campus_canteen.Features.Me;

/// <summary>
/// Reads identity data from the validated access token. JwtBearer maps the standard
/// OIDC claims (sub, given_name, family_name) to ClaimTypes.*; the raw names are the fallback.
/// </summary>
public static class ClaimsPrincipalExtensions
{
  public static string GetUserId(this ClaimsPrincipal user) =>
    user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub") ?? string.Empty;

  public static string? GetUsername(this ClaimsPrincipal user) =>
    user.FindFirstValue("preferred_username") ?? user.FindFirstValue(ClaimTypes.Name);

  public static string? GetFirstName(this ClaimsPrincipal user) =>
    user.FindFirstValue(ClaimTypes.GivenName) ?? user.FindFirstValue("given_name");

  public static string? GetLastName(this ClaimsPrincipal user) =>
    user.FindFirstValue(ClaimTypes.Surname) ?? user.FindFirstValue("family_name");

  public static IReadOnlyList<string> GetRoles(this ClaimsPrincipal user) =>
    user.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();
}

// Infrastructure/TestAuthHandler.cs
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Test-only authentication handler used exclusively in the integration test
/// host (the "Testing" environment). It lets tests act as a given Keycloak
/// realm role without a live Keycloak:
///
///   X-Test-Role: student        -> authenticated user with role "student"
///   X-Test-Role: kitchen-staff  -> authenticated user with role "kitchen-staff"
///   (header absent or "anonymous") -> NO authenticated user (AuthenticateResult.NoResult)
///
/// The produced ClaimsPrincipal carries a ClaimTypes.Role claim using the exact
/// Keycloak realm role string, so the real KitchenStaff / StudentOnly /
/// Authenticated policies evaluate identically to production. This handler
/// never runs in Development or Production — it is only registered as the
/// default scheme by CanteenWebApplicationFactory.
/// </summary>
public sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Test";
    public const string RoleHeader = "X-Test-Role";

    /// <summary>
    /// Optional: the account id (the "sub" claim) of the caller. Lets one test act as two
    /// different users with the same role. Defaults to "test-{role}" when absent.
    /// </summary>
    public const string UserHeader = "X-Test-User";
    public const string AnonymousValue = "anonymous";

    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(RoleHeader, out var values))
        {
            // No header => anonymous. Protected endpoints must return 401.
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var role = values.ToString().Trim();
        if (string.IsNullOrEmpty(role) ||
            string.Equals(role, AnonymousValue, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var userId = Request.Headers.TryGetValue(UserHeader, out var users) && !string.IsNullOrWhiteSpace(users.ToString())
            ? users.ToString().Trim()
            : $"test-{role}";

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, userId),
            new Claim(ClaimTypes.GivenName, "Test"),
            new Claim(ClaimTypes.Surname, userId),
            new Claim(ClaimTypes.Role, role),
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

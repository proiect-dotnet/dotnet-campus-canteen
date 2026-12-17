using System.Net;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace dotnet_campus_canteen.Tests.Infrastructure.RateLimiting;

/// <summary>
/// The fixed-window rate limiter is OFF in the Testing environment
/// (appsettings.Testing.json sets RateLimiting:Enabled = false) so the rest of
/// the suite is never throttled. These tests re-enable it with a tiny permit
/// limit through a configuration override and prove:
///   - an authenticated /api/v2 caller gets 429 once over the limit,
///   - the v1 (anonymous) surface is never throttled,
///   - two different users have independent budgets (per-user partitioning).
/// </summary>
public class RateLimitingTests
{
    private const int PermitLimit = 3;

    /// <summary>
    /// A factory that turns the limiter back ON with a small window so the test
    /// can exhaust it in a few requests. The limiter reads configuration at
    /// startup, so the override goes through ConfigureAppConfiguration.
    /// </summary>
    private sealed class RateLimitedFactory : CanteenWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:WindowSeconds"] = "60",
                    ["RateLimiting:PermitLimit"] = PermitLimit.ToString(),
                    ["RateLimiting:QueueLimit"] = "0",
                });
            });
        }
    }

    private static HttpClient StudentClient(RateLimitedFactory factory, string userId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, KeycloakRealmRoles.Student);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);
        return client;
    }

    // A read-only /api/v2 endpoint that only needs an authenticated user and no
    // request body, so it is cheap to call repeatedly.
    private static string V2Path =>
        $"/api/v2/menus/{DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)):yyyy-MM-dd}/pickup-windows";

    [Fact]
    public async Task Given_AuthenticatedUser_When_OverThePermitLimit_Then_Returns429()
    {
        await using var factory = new RateLimitedFactory();
        var client = StudentClient(factory, "ana-ratelimit");

        // The first PermitLimit requests pass (status is not 429).
        for (var i = 0; i < PermitLimit; i++)
        {
            var ok = await client.GetAsync(V2Path);
            ok.StatusCode.Should().NotBe((HttpStatusCode)429,
                $"request #{i + 1} is within the permit limit of {PermitLimit}");
        }

        // The next one is over the limit.
        var rejected = await client.GetAsync(V2Path);
        rejected.StatusCode.Should().Be((HttpStatusCode)429);
        rejected.Headers.Should().ContainKey("Retry-After");
    }

    [Fact]
    public async Task Given_TwoDifferentUsers_When_OneIsThrottled_Then_TheOtherIsNot()
    {
        await using var factory = new RateLimitedFactory();
        var ana = StudentClient(factory, "ana-independent");
        var bob = StudentClient(factory, "bob-independent");

        // Exhaust Ana's budget.
        for (var i = 0; i <= PermitLimit; i++)
        {
            await ana.GetAsync(V2Path);
        }

        var anaRejected = await ana.GetAsync(V2Path);
        anaRejected.StatusCode.Should().Be((HttpStatusCode)429);

        // Bob has his own partition and is unaffected.
        var bobOk = await bob.GetAsync(V2Path);
        bobOk.StatusCode.Should().NotBe((HttpStatusCode)429);
    }

    [Fact]
    public async Task Given_V1AnonymousSurface_When_ManyRequests_Then_NeverThrottled()
    {
        await using var factory = new RateLimitedFactory();
        var client = factory.CreateClient();

        // The v1 exchange-rate endpoint is anonymous and outside /api/v2, so the
        // limiter must never touch it even well past the permit limit.
        for (var i = 0; i < PermitLimit * 3; i++)
        {
            var response = await client.GetAsync("/api/v1/exchange-rate");
            response.StatusCode.Should().NotBe((HttpStatusCode)429,
                $"v1 request #{i + 1} is outside the throttled /api/v2 surface");
        }
    }
}

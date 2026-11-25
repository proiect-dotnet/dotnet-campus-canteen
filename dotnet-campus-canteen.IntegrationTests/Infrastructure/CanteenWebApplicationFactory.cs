// Infrastructure/CanteenWebApplicationFactory.cs
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Boots the real application with an isolated, named, in-memory SQLite
/// database. The SqliteConnection is kept open for the factory's lifetime
/// so that the in-memory database is not destroyed between EF Core calls.
/// </summary>
public class CanteenWebApplicationFactory : WebApplicationFactory<Program>, IAsyncDisposable
{
    // One open connection keeps the in-memory database alive for this test.
    private readonly SqliteConnection _keepAliveConnection;
    private readonly TimeSpan _timeOfDay;

    public CanteenWebApplicationFactory(TimeSpan? timeOfDay = null)
    {
        _timeOfDay = timeOfDay ?? TimeSpan.FromHours(9);
        var dbName = $"test_{Guid.NewGuid():N}";
        _keepAliveConnection = new SqliteConnection(
            $"DataSource={dbName};Mode=Memory;Cache=Shared");
        _keepAliveConnection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // Remove the production DbContext registration.
            var toRemove = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<CampusCanteenDbContext>))
                .ToList();
            foreach (var d in toRemove)
                services.Remove(d);

            // Point CampusCanteenDbContext at the same named in-memory SQLite database.
            // Cache=Shared lets EF Core open new connections to the same DB.
            services.AddDbContext<CampusCanteenDbContext>(options =>
                options.UseSqlite(_keepAliveConnection.ConnectionString));

            // Replace TimeProvider with our test provider
            var timeProviderDescriptors = services
                .Where(d => d.ServiceType == typeof(TimeProvider))
                .ToList();
            foreach (var d in timeProviderDescriptors)
                services.Remove(d);

            services.AddSingleton<TimeProvider>(new FixedTimeProvider(_timeOfDay));
        });

        // Replace the real Keycloak JWT scheme with the test scheme. This runs
        // after the app's own service registration, so it wins. It is confined
        // to this factory (the "Testing" environment) — production/dev keep the
        // real Keycloak JWT bearer. The authorization POLICIES are left intact,
        // so KitchenStaff / StudentOnly / Authenticated evaluate exactly as in
        // production against the identity the test handler builds.
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName, _ => { });
        });
    }

    /// <summary>
    /// An HttpClient that authenticates as a Keycloak "student" on every request.
    /// </summary>
    public HttpClient CreateStudentClient() => CreateClientForRole(KeycloakRealmRoles.Student);

    /// <summary>
    /// An HttpClient that authenticates as a Keycloak "kitchen-staff" on every request.
    /// </summary>
    public HttpClient CreateKitchenClient() => CreateClientForRole(KeycloakRealmRoles.KitchenStaff);

    private HttpClient CreateClientForRole(string role)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        return client;
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _keepAliveConnection.DisposeAsync();
    }
}

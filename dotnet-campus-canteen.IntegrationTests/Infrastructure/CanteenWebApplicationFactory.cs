// Infrastructure/CanteenWebApplicationFactory.cs
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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

        // Point the runtime-settings overlay configuration source at the SAME in-memory SQLite
        // database the test DbContext uses, so a PUT /admin/settings override written by a test
        // is read back by the overlay (and flows into IOptionsSnapshot) without a restart.
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Settings:OverlayConnectionString"] = _keepAliveConnection.ConnectionString,
            });
        });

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

    /// <summary>
    /// Builds a SignalR <see cref="HubConnection"/> to the order hub that routes through
    /// this factory's in-memory test server. Pass a Keycloak realm role (or null for an
    /// anonymous, unauthenticated connection). When a role is given, the test auth header
    /// is attached and a stable subject is supplied so the hub can form the student group.
    /// The in-memory test server does not support raw WebSockets, so long polling is used.
    /// </summary>
    public HubConnection CreateHubConnection(string? role, string? subject = null)
    {
        var server = Server;
        var builder = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, "/hubs/orders"), HttpTransportType.LongPolling, options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                if (role is not null)
                {
                    options.Headers[TestAuthHandler.RoleHeader] = role;
                }

                if (subject is not null)
                {
                    options.Headers[TestAuthHandler.SubjectHeader] = subject;
                }
            });

        return builder.Build();
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _keepAliveConnection.DisposeAsync();
    }
}

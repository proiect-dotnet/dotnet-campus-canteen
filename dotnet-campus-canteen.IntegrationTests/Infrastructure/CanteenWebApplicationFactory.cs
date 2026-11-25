// Infrastructure/CanteenWebApplicationFactory.cs
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Infrastructure;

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
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _keepAliveConnection.DisposeAsync();
    }
}

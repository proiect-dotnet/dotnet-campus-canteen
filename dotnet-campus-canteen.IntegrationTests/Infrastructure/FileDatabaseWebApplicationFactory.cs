using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Infrastructure;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Same host as <see cref="CanteenWebApplicationFactory"/>, but on a private temporary SQLite FILE
/// instead of a shared-cache in-memory database. With shared cache, two connections writing at the
/// same time can fail immediately with SQLITE_LOCKED (the busy timeout does not apply), which is what
/// makes ConcurrentOrderTests flaky. A file database uses normal file locks and waits up to the busy
/// timeout, so a real race between two HTTP requests ends deterministically: one wins, one gets 409.
/// </summary>
public sealed class FileDatabaseWebApplicationFactory : CanteenWebApplicationFactory
{
    public string DatabasePath { get; } = Path.Combine(Path.GetTempPath(), $"canteen_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureServices(services =>
        {
            var toRemove = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<CampusCanteenDbContext>))
                .ToList();
            foreach (var d in toRemove)
                services.Remove(d);

            services.AddDbContext<CampusCanteenDbContext>(options =>
                options.UseSqlite($"Data Source={DatabasePath};Default Timeout=30;Pooling=False"));
        });
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { DatabasePath, DatabasePath + "-wal", DatabasePath + "-shm", DatabasePath + "-journal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}

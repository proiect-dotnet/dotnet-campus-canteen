using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.StockAlerts.Realtime;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.StockAlerts;

/// <summary>
/// Per-dish forecast that the test controls: every dish predicts 0 portions unless the test sets a value,
/// so the stock levels do not depend on the synthetic history or on today's date.
/// </summary>
public sealed class ControlledMenuItemForecaster : IMenuItemDemandForecaster
{
    public Dictionary<Guid, int> PortionsPerDay { get; } = [];

    public IReadOnlyList<MenuItemForecast> Forecast(IReadOnlyCollection<MenuItem> menuItems, int horizon) =>
        menuItems
            .Select(item =>
            {
                var portions = PortionsPerDay.GetValueOrDefault(item.Id);
                var points = Enumerable.Repeat(new ForecastPoint(portions, portions, portions), horizon).ToList();
                return new MenuItemForecast(item.Id, ForecastMethod.Baseline, DateOnly.FromDateTime(DateTime.Today).AddDays(1), points);
            })
            .ToList();

    public ForecastEvaluationReport Evaluate(IReadOnlyCollection<MenuItem> menuItems) =>
        new(null, menuItems.Select(item => new MenuItemEvaluation(item.Id, null)).ToList());
}

/// <summary>
/// The real app on a private temporary SQLite FILE (each request opens its own connection, no shared in-memory
/// connection that would serialize everything) with the controlled forecaster.
/// </summary>
public sealed class StockAlertWebApplicationFactory : CanteenWebApplicationFactory
{
    public ControlledMenuItemForecaster Forecaster { get; } = new();

    public string DatabasePath { get; } = Path.Combine(Path.GetTempPath(), $"canteen_stock_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureServices(services =>
        {
            foreach (var d in services.Where(d => d.ServiceType == typeof(DbContextOptions<CampusCanteenDbContext>)).ToList())
            {
                services.Remove(d);
            }

            services.AddDbContext<CampusCanteenDbContext>(options =>
                options.UseSqlite($"Data Source={DatabasePath};Default Timeout=30;Pooling=False"));
        });

        builder.ConfigureTestServices(services =>
        {
            foreach (var d in services.Where(d => d.ServiceType == typeof(IMenuItemDemandForecaster)).ToList())
            {
                services.Remove(d);
            }

            services.AddSingleton<IMenuItemDemandForecaster>(Forecaster);
        });
    }

    /// <summary>A SignalR connection to /hubs/stock (long polling: the test server has no raw WebSockets).</summary>
    public HubConnection CreateStockHubConnection(string? role, string? subject = null)
    {
        var server = Server;
        return new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, StockAlertHub.Path), HttpTransportType.LongPolling, options =>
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
            })
            .Build();
    }

    public async Task InitializeDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>().Database.EnsureCreatedAsync();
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

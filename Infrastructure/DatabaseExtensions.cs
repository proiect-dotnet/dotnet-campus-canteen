using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using dotnet_campus_canteen.Infrastructure.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure;

public static class DatabaseExtensions
{
  public static IServiceCollection InitDatabaseConnections(this IServiceCollection services, IConfiguration configuration)
  {
    services.AddDbContext<CampusCanteenDbContext>(options =>
    {
      options.UseSqlite(configuration.GetConnectionString("DefaultConnection")
                        ?? "Data Source=campus_canteen.db");
    });

    services.AddSingleton<IEncryptionService, AesEncryptionService>();
    services.AddScoped<IMenuItemRepository, SqliteMenuItemRepository>();
    services.AddScoped<IDailyMenuRepository, SqliteDailyMenuRepository>();
    services.AddScoped<IStudentRepository, SqliteStudentRepository>();
    services.AddScoped<IOrderRepository, SqliteOrderRepository>();
    services.AddScoped<IOrderFeedbackRepository, SqliteOrderFeedbackRepository>();
    services.AddScoped<IStockRepository, SqliteStockRepository>();
    services.AddScoped<IUnitOfWork, SqliteUnitOfWork>();
    services.AddScoped<dotnet_campus_canteen.Domain.Loyalty.ILoyaltyRepository, SqliteLoyaltyRepository>();
    services.AddScoped<IDataSeeder, DataSeeder>();
    services.AddScoped<Settings.ISettingsStore, Settings.SqliteSettingsStore>();

    return services;
  }

  public static async Task<WebApplication> InitializeDatabaseAsync(this WebApplication app, string[]? args = null)
  {
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();

    bool shouldRecreate = (args != null && args.Any(a =>
        string.Equals(a, "--recreate-db", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a, "--fresh-db", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a, "-r", StringComparison.OrdinalIgnoreCase)))
      || app.Configuration.GetValue<bool>("recreate-db")
      || app.Configuration.GetValue<bool>("fresh-db");

    if (shouldRecreate)
    {
      await db.Database.EnsureDeletedAsync();
      await db.Database.MigrateAsync();

      var seeder = scope.ServiceProvider.GetRequiredService<IDataSeeder>();
      var seedingOptions = scope.ServiceProvider.GetService<IOptions<DataSeedingOptions>>()?.Value
                           ?? DataSeedingOptions.CreateDefault();
      // The option array properties default to EMPTY (so the config binder cannot double them).
      // When no DataSeeding configuration is bound, fall back to the built-in defaults per field
      // so the seeder always has service hours to work with.
      var defaults = DataSeedingOptions.CreateDefault();
      var seederOptions = new DataSeederOptions
      {
        LunchHours = seedingOptions.LunchHours.Length > 0 ? seedingOptions.LunchHours : defaults.LunchHours,
        DinnerHours = seedingOptions.DinnerHours.Length > 0 ? seedingOptions.DinnerHours : defaults.DinnerHours,
        SlotMinutes = seedingOptions.SlotMinutes.Length > 0 ? seedingOptions.SlotMinutes : defaults.SlotMinutes,
      };
      await seeder.SeedAsync(db, seederOptions);
      app.Logger.LogInformation("Database recreated and seeded with fresh valid random data.");
    }
    else
    {
      await db.Database.MigrateAsync();
    }

    return app;
  }
}

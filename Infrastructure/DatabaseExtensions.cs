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
    services.AddScoped<IDataSeeder, DataSeeder>();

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
                           ?? new DataSeedingOptions();
      var seederOptions = new DataSeederOptions
      {
        LunchHours = seedingOptions.LunchHours,
        DinnerHours = seedingOptions.DinnerHours,
        SlotMinutes = seedingOptions.SlotMinutes,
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

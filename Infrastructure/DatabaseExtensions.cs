using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using dotnet_campus_canteen.Infrastructure.Encryption;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public static class DatabaseExtensions
{
  public static IServiceCollection InitDatabaseConnections(this IServiceCollection services, IConfiguration configuration)
  {
    services.AddDbContext<AppDbContext>(options =>
    {
      options.UseSqlite(configuration.GetConnectionString("DefaultConnection")
                        ?? "Data Source=campus_canteen.db");
    });

    services.AddSingleton<IEncryptionService, AesEncryptionService>();
    services.AddScoped<IMenuItemRepository, SqliteMenuItemRepository>();
    services.AddScoped<IDailyMenuRepository, SqliteDailyMenuRepository>();
    services.AddScoped<IStudentRepository, SqliteStudentRepository>();
    services.AddScoped<IOrderRepository, SqliteOrderRepository>();
    services.AddScoped<IStockRepository, SqliteStockRepository>();
    services.AddScoped<IDataSeeder, DataSeeder>();

    return services;
  }

  public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
  {
    return services.InitDatabaseConnections(configuration);
  }

  public static WebApplicationBuilder InitDatabaseConnections(this WebApplicationBuilder builder)
  {
    builder.Services.InitDatabaseConnections(builder.Configuration);
    return builder;
  }

  public static async Task<WebApplication> InitializeDatabaseAsync(this WebApplication app, string[]? args = null)
  {
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    bool shouldRecreate = (args != null && args.Any(a =>
        string.Equals(a, "--recreate-db", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a, "--fresh-db", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a, "-r", StringComparison.OrdinalIgnoreCase)))
      || app.Configuration.GetValue<bool>("recreate-db")
      || app.Configuration.GetValue<bool>("fresh-db");

    if (shouldRecreate)
    {
      await db.Database.EnsureDeletedAsync();
      await db.Database.EnsureCreatedAsync();

      var seeder = scope.ServiceProvider.GetRequiredService<IDataSeeder>();
      await seeder.SeedAsync(db);
      app.Logger.LogInformation("Database recreated and seeded with fresh valid random data.");
    }
    else
    {
      await db.Database.EnsureCreatedAsync();
    }

    return app;
  }

  public static WebApplication InitializeDatabase(this WebApplication app)
  {
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    return app;
  }
}

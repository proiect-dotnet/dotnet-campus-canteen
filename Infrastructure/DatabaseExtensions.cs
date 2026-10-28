using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Domain.Students;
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

    services.AddScoped<IMenuItemRepository, SqliteMenuItemRepository>();
    services.AddScoped<IDailyMenuRepository, SqliteDailyMenuRepository>();
    services.AddScoped<IStudentRepository, SqliteStudentRepository>();
    services.AddScoped<IOrderRepository, SqliteOrderRepository>();
    services.AddSingleton<IStockRepository, InMemoryStockRepository>();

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

  public static WebApplication InitializeDatabase(this WebApplication app)
  {
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    return app;
  }
}

using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class AppDbContext : DbContext
{
  public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
  {
  }

  public DbSet<MenuItem> MenuItems => Set<MenuItem>();
  public DbSet<DailyMenu> DailyMenus => Set<DailyMenu>();
  public DbSet<Student> Students => Set<Student>();
  public DbSet<Order> Orders => Set<Order>();
  public DbSet<StockItem> Stocks => Set<StockItem>();

  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    base.OnModelCreating(modelBuilder);
    modelBuilder.Ignore<OrderLine>();
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
  }
}

using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure.Configurations;
using dotnet_campus_canteen.Infrastructure.Encryption;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class CampusCanteenDbContext : DbContext
{
  private readonly IEncryptionService _encryptionService;

  public CampusCanteenDbContext(
    DbContextOptions<CampusCanteenDbContext> options,
    IEncryptionService? encryptionService = null) : base(options)
  {
    _encryptionService = encryptionService ?? AesEncryptionService.Instance;
  }

  public DbSet<MenuItem> MenuItems => Set<MenuItem>();
  public DbSet<DailyMenu> DailyMenus => Set<DailyMenu>();
  public DbSet<Student> Students => Set<Student>();
  public DbSet<Order> Orders => Set<Order>();
  public DbSet<StockItem> Stocks => Set<StockItem>();

  public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
  {
    PopulatePhoneNumberHashes();
    BumpConcurrencyTokens();
    return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
  }

  // Increment the application-maintained "Version" concurrency token for every modified
  // entity that has one (the Order shadow property and StockItem.Version). SQLite has no
  // native rowversion, so bumping the int here is what makes optimistic concurrency work:
  // a stale update carries the old Version in its WHERE clause and affects zero rows,
  // which EF surfaces as DbUpdateConcurrencyException. Runs before base so the new value
  // is part of the UPDATE.
  private void BumpConcurrencyTokens()
  {
    foreach (var entry in ChangeTracker.Entries())
    {
      if (entry.State != EntityState.Modified)
      {
        continue;
      }

      var versionProperty = entry.Metadata.FindProperty("Version");
      if (versionProperty is null || versionProperty.ClrType != typeof(int))
      {
        continue;
      }

      var member = entry.Property("Version");
      member.CurrentValue = (int)(member.CurrentValue ?? 0) + 1;
    }
  }

  private void PopulatePhoneNumberHashes()
  {
    foreach (var entry in ChangeTracker.Entries<Student>())
    {
      if (entry.State is EntityState.Added or EntityState.Modified)
      {
        var phoneProperty = entry.Property(s => s.PhoneNumber);
        var hashProperty = entry.Property<string>("PhoneNumberHash");
        if ((entry.State == EntityState.Added || phoneProperty.IsModified || string.IsNullOrEmpty(hashProperty.CurrentValue)) && !string.IsNullOrEmpty(phoneProperty.CurrentValue))
        {
          hashProperty.CurrentValue = _encryptionService.ComputePhoneHash(phoneProperty.CurrentValue);
        }
      }
    }
  }

  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    base.OnModelCreating(modelBuilder);
    modelBuilder.Ignore<OrderLine>();
    modelBuilder.ApplyConfiguration(new StudentConfiguration(_encryptionService));
    modelBuilder.ApplyConfigurationsFromAssembly(
      typeof(CampusCanteenDbContext).Assembly,
      type => type != typeof(StudentConfiguration));
  }
}

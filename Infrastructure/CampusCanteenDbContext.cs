using System.Text.Json;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure.Configurations;
using dotnet_campus_canteen.Infrastructure.Encryption;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class CampusCanteenDbContext : DbContext
{
  private static readonly JsonSerializerOptions OutboxSerializerOptions = new(JsonSerializerDefaults.Web);

  private readonly IEncryptionService _encryptionService;
  private readonly TimeProvider _timeProvider;

  public CampusCanteenDbContext(
    DbContextOptions<CampusCanteenDbContext> options,
    IEncryptionService? encryptionService = null,
    TimeProvider? timeProvider = null) : base(options)
  {
    _encryptionService = encryptionService ?? AesEncryptionService.Instance;
    _timeProvider = timeProvider ?? TimeProvider.System;
  }

  public DbSet<MenuItem> MenuItems => Set<MenuItem>();
  public DbSet<DailyMenu> DailyMenus => Set<DailyMenu>();
  public DbSet<Student> Students => Set<Student>();
  public DbSet<Order> Orders => Set<Order>();
  public DbSet<OrderFeedback> OrderFeedbacks => Set<OrderFeedback>();
  public DbSet<StockItem> Stocks => Set<StockItem>();
  public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
  public DbSet<CachedExchangeRate> CachedExchangeRates => Set<CachedExchangeRate>();
  public DbSet<dotnet_campus_canteen.Domain.Payments.Payment> Payments => Set<dotnet_campus_canteen.Domain.Payments.Payment>();
  public DbSet<dotnet_campus_canteen.Infrastructure.Settings.AppSetting> AppSettings => Set<dotnet_campus_canteen.Infrastructure.Settings.AppSetting>();
  public DbSet<dotnet_campus_canteen.Domain.Loyalty.LoyaltyAccount> LoyaltyAccounts => Set<dotnet_campus_canteen.Domain.Loyalty.LoyaltyAccount>();
  public DbSet<dotnet_campus_canteen.Domain.Loyalty.LoyaltyTransaction> LoyaltyTransactions => Set<dotnet_campus_canteen.Domain.Loyalty.LoyaltyTransaction>();

  public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
  {
    DrainDomainEventsToOutbox();
    PopulatePhoneNumberHashes();
    BumpConcurrencyTokens();
    return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
  }

  // Serialize every pending domain event on each tracked aggregate into an OutboxMessage
  // row. Running here, before base.SaveChangesAsync, writes the outbox rows in the SAME
  // SaveChanges/transaction as the aggregate change, so the event is persisted atomically
  // with the state that produced it — it cannot be lost by a crash between the two writes.
  // The new OutboxMessage rows are Added (not Modified), so BumpConcurrencyTokens below
  // leaves them alone and only bumps the aggregate's Version. Events are cleared after
  // draining so a second SaveChanges on the same context does not re-enqueue them.
  private void DrainDomainEventsToOutbox()
  {
    // Materialize first: adding OutboxMessage entities to the change tracker below mutates
    // the tracked-entries collection, which would break enumeration of a lazy sequence.
    var aggregates = ChangeTracker.Entries<AggregateRoot>()
      .Select(entry => entry.Entity)
      .Where(entity => entity.DomainEvents.Count > 0)
      .ToList();

    foreach (var aggregate in aggregates)
    {
      foreach (var domainEvent in aggregate.DomainEvents)
      {
        var message = new OutboxMessage
        {
          Id = Guid.NewGuid(),
          Type = domainEvent.GetType().Name,
          Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), OutboxSerializerOptions),
          OccurredAt = domainEvent.OccurredAt ?? _timeProvider.GetUtcNow(),
          Attempts = 0,
          ProcessedAt = null,
          NextAttemptAt = null,
        };

        OutboxMessages.Add(message);
      }

      aggregate.ClearDomainEvents();
    }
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

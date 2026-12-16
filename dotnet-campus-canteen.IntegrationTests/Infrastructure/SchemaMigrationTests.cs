using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.DataSeeding;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Proves the EF Core model still migrates cleanly and loads data after the redundant
/// primary-key indexes were removed (migration RemoveRedundantPrimaryKeyIndexes). Uses a
/// real on-disk SQLite database and the production <see cref="DbContext.Database"/>.MigrateAsync
/// path (the same one <c>DatabaseExtensions.InitializeDatabaseAsync</c> uses in production),
/// not EnsureCreated, so the full migration history is exercised end to end.
/// </summary>
public sealed class SchemaMigrationTests : IDisposable
{
  private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"schema_migration_{Guid.NewGuid():N}.db");

  public void Dispose()
  {
    SqliteConnection.ClearAllPools();
    if (File.Exists(_dbPath))
    {
      File.Delete(_dbPath);
    }
  }

  private DbContextOptions<CampusCanteenDbContext> Options() =>
    new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite($"Data Source={_dbPath}")
      .Options;

  [Fact]
  public async Task Given_FreshDatabase_When_MigrationsApplied_Then_SchemaBuildsAndSeedDataLoads()
  {
    // Arrange & Act: apply the full migration chain, including the index-removal migration.
    await using (var context = new CampusCanteenDbContext(Options()))
    {
      await context.Database.MigrateAsync();

      var seeder = new DataSeeder();
      await seeder.SeedAsync(context, new DataSeederOptions { Seed = 100 });
    }

    // Assert: data is readable from a fresh context against the migrated schema.
    await using (var verifyContext = new CampusCanteenDbContext(Options()))
    {
      (await verifyContext.MenuItems.CountAsync()).Should().BeGreaterThan(0);
      (await verifyContext.Students.CountAsync()).Should().BeGreaterThan(0);
      (await verifyContext.DailyMenus.CountAsync()).Should().BeGreaterThan(0);
      (await verifyContext.Orders.CountAsync()).Should().BeGreaterThan(0);
      (await verifyContext.Stocks.CountAsync()).Should().BeGreaterThan(0);

      // No pending model changes: the snapshot matches the applied migrations.
      var pending = await verifyContext.Database.GetPendingMigrationsAsync();
      pending.Should().BeEmpty();
    }
  }

  [Fact]
  public async Task Given_MigratedDatabase_When_IndexesInspected_Then_RedundantPrimaryKeyIndexesAreAbsent()
  {
    // Arrange
    await using var context = new CampusCanteenDbContext(Options());
    await context.Database.MigrateAsync();

    // Act: query SQLite's index catalogue directly.
    var connection = (SqliteConnection)context.Database.GetDbConnection();
    await connection.OpenAsync();
    using var command = connection.CreateCommand();
    command.CommandText =
      "SELECT name FROM sqlite_master WHERE type = 'index' AND name IN " +
      "('IX_Students_Id', 'IX_Orders_Id', 'IX_MenuItems_Id', 'IX_DailyMenus_Id')";

    var redundantIndexes = new List<string>();
    using (var reader = await command.ExecuteReaderAsync())
    {
      while (await reader.ReadAsync())
      {
        redundantIndexes.Add(reader.GetString(0));
      }
    }

    // Assert: the removed primary-key indexes are gone, but genuine secondary indexes remain.
    redundantIndexes.Should().BeEmpty();

    using var secondaryCommand = connection.CreateCommand();
    secondaryCommand.CommandText =
      "SELECT name FROM sqlite_master WHERE type = 'index' AND name IN " +
      "('IX_Students_LastName', 'IX_Orders_StudentId', 'IX_MenuItems_Name', 'IX_DailyMenus_MenuDate')";
    var secondaryIndexes = new List<string>();
    using (var reader = await secondaryCommand.ExecuteReaderAsync())
    {
      while (await reader.ReadAsync())
      {
        secondaryIndexes.Add(reader.GetString(0));
      }
    }

    secondaryIndexes.Should().Contain(new[]
    {
      "IX_Students_LastName", "IX_Orders_StudentId", "IX_MenuItems_Name", "IX_DailyMenus_MenuDate"
    });
  }

  [Fact]
  public async Task Given_FreshDatabase_When_MigrationsApplied_Then_LoyaltyTablesAndUniqueIndexExist()
  {
    // Arrange
    await using var context = new CampusCanteenDbContext(Options());
    await context.Database.MigrateAsync();

    var connection = (SqliteConnection)context.Database.GetDbConnection();
    await connection.OpenAsync();

    // Act: the AddLoyaltyRewards migration must create both tables...
    using var tablesCommand = connection.CreateCommand();
    tablesCommand.CommandText =
      "SELECT name FROM sqlite_master WHERE type = 'table' AND name IN " +
      "('LoyaltyAccounts', 'LoyaltyTransactions')";
    var tables = new List<string>();
    using (var reader = await tablesCommand.ExecuteReaderAsync())
    {
      while (await reader.ReadAsync())
      {
        tables.Add(reader.GetString(0));
      }
    }

    // ...the unique idempotency index...
    using var indexCommand = connection.CreateCommand();
    indexCommand.CommandText =
      "SELECT name, \"unique\" FROM pragma_index_list('LoyaltyTransactions') " +
      "WHERE name = 'IX_LoyaltyTransactions_ReferenceType_ReferenceId_TransactionType'";
    string? idempotencyIndexName = null;
    var idempotencyIndexUnique = 0L;
    using (var reader = await indexCommand.ExecuteReaderAsync())
    {
      if (await reader.ReadAsync())
      {
        idempotencyIndexName = reader.GetString(0);
        idempotencyIndexUnique = reader.GetInt64(1);
      }
    }

    // ...and the additive nullable Order columns.
    using var columnsCommand = connection.CreateCommand();
    columnsCommand.CommandText =
      "SELECT name FROM pragma_table_info('Orders') WHERE name IN " +
      "('RewardCode', 'RedeemedPoints', 'DiscountAmount')";
    var orderColumns = new List<string>();
    using (var reader = await columnsCommand.ExecuteReaderAsync())
    {
      while (await reader.ReadAsync())
      {
        orderColumns.Add(reader.GetString(0));
      }
    }

    // Assert
    tables.Should().Contain(new[] { "LoyaltyAccounts", "LoyaltyTransactions" });
    idempotencyIndexName.Should().NotBeNull("the unique idempotency index must exist");
    idempotencyIndexUnique.Should().Be(1, "the idempotency index must be UNIQUE");
    orderColumns.Should().Contain(new[] { "RewardCode", "RedeemedPoints", "DiscountAmount" });

    var pending = await context.Database.GetPendingMigrationsAsync();
    pending.Should().BeEmpty();
  }
}

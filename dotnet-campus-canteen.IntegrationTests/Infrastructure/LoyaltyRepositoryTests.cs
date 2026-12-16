using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Pins the loyalty persistence contract against a real SQLite database: lazy account creation,
/// account Version bump on update, and — the critical guarantee — that the unique index on
/// (ReferenceType, ReferenceId, TransactionType) rejects a duplicate ledger entry so a duplicated
/// pickup/cancel/noshow event can never double-award or double-refund points. One private
/// in-memory connection, no timing, so nothing here is flaky. The repository stages entities
/// without saving (the ambient unit of work owns the transaction), so these tests save through
/// the context the same way the UoW would.
/// </summary>
public sealed class LoyaltyRepositoryTests : IDisposable
{
  private readonly SqliteConnection _connection;
  private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

  public LoyaltyRepositoryTests()
  {
    _connection = new SqliteConnection("Data Source=:memory:");
    _connection.Open();
    using var context = NewContext();
    context.Database.EnsureCreated();
  }

  public void Dispose() => _connection.Dispose();

  private CampusCanteenDbContext NewContext()
  {
    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .Options;
    return new CampusCanteenDbContext(options);
  }

  private static LoyaltyTransaction Earned(Guid studentId, Guid orderId, long delta) =>
    LoyaltyAccount.Create(studentId).Value.Earn(delta, "Order", orderId, "pickup", Now).Value;

  [Fact]
  public async Task Given_NoAccount_When_GetOrCreate_Then_CreatesTrackedZeroBalanceAccount()
  {
    // Arrange
    var studentId = Guid.NewGuid();
    await using var context = NewContext();
    var repo = new SqliteLoyaltyRepository(context);

    // Act
    var result = await repo.GetOrCreateAccountAsync(studentId);
    await context.SaveChangesAsync();

    // Assert
    result.IsSuccess.Should().BeTrue();
    result.Value.PointsBalance.Should().Be(0);
    await using var verify = NewContext();
    (await verify.LoyaltyAccounts.SingleAsync()).StudentId.Should().Be(studentId);
  }

  [Fact]
  public async Task Given_ExistingAccount_When_GetOrCreate_Then_ReturnsSameRow()
  {
    // Arrange
    var studentId = Guid.NewGuid();
    await using (var seed = NewContext())
    {
      (await new SqliteLoyaltyRepository(seed).GetOrCreateAccountAsync(studentId)).Value
        .Earn(100, "Order", Guid.NewGuid(), null, Now);
      await seed.SaveChangesAsync();
    }

    await using var context = NewContext();

    // Act
    var account = (await new SqliteLoyaltyRepository(context).GetOrCreateAccountAsync(studentId)).Value;

    // Assert
    account.PointsBalance.Should().Be(100);
    (await context.LoyaltyAccounts.CountAsync()).Should().Be(1);
  }

  [Fact]
  public async Task Given_ModifiedAccount_When_Saved_Then_VersionBumps()
  {
    // Arrange
    var studentId = Guid.NewGuid();
    await using (var seed = NewContext())
    {
      (await new SqliteLoyaltyRepository(seed).GetOrCreateAccountAsync(studentId)).Value
        .Earn(100, "Order", Guid.NewGuid(), null, Now);
      await seed.SaveChangesAsync();
    }

    await using var context = NewContext();
    var account = (await new SqliteLoyaltyRepository(context).GetOrCreateAccountAsync(studentId)).Value;
    account.Earn(50, "Order", Guid.NewGuid(), null, Now);

    // Act
    await context.SaveChangesAsync();

    // Assert
    await using var verify = NewContext();
    var stored = await verify.LoyaltyAccounts.SingleAsync();
    stored.PointsBalance.Should().Be(150);
    stored.Version.Should().Be(1);
  }

  [Fact]
  public async Task Given_DuplicateIdempotencyKey_When_SecondTransactionSaved_Then_UniqueIndexRejectsIt()
  {
    // Arrange: an Earned entry for one order is already stored.
    var studentId = Guid.NewGuid();
    var orderId = Guid.NewGuid();
    await using (var seed = NewContext())
    {
      seed.LoyaltyTransactions.Add(Earned(studentId, orderId, 100));
      await seed.SaveChangesAsync();
    }

    // Act: a second Earned entry for the SAME (Order, orderId, Earned) key is forced in,
    // bypassing the repository pre-check, exactly like a duplicated/redelivered pickup event.
    await using var context = NewContext();
    context.LoyaltyTransactions.Add(Earned(studentId, orderId, 100));
    var act = () => context.SaveChangesAsync();

    // Assert: the DB — not the pre-check — is the guarantee.
    (await act.Should().ThrowAsync<DbUpdateException>())
      .Which.InnerException.Should().BeOfType<SqliteException>()
      .Which.SqliteErrorCode.Should().Be(19);
  }

  [Fact]
  public async Task Given_ExistingEntry_When_AddTransactionAsync_Then_PreCheckReturnsConflictMappedTo409()
  {
    // Arrange
    var studentId = Guid.NewGuid();
    var orderId = Guid.NewGuid();
    await using (var seed = NewContext())
    {
      seed.LoyaltyTransactions.Add(Earned(studentId, orderId, 100));
      await seed.SaveChangesAsync();
    }

    await using var context = NewContext();

    // Act
    var result = await new SqliteLoyaltyRepository(context).AddTransactionAsync(Earned(studentId, orderId, 100));

    // Assert
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("LoyaltyTransactionConflict");
    result.Error.GetKind().Should().Be(ErrorKind.Conflict);
  }

  [Fact]
  public async Task Given_SameReferenceDifferentType_When_BothSaved_Then_BothAllowed()
  {
    // Arrange: Redeemed at checkout then Refunded on cancel share (Order, orderId) but differ in
    // TransactionType, so both are valid distinct ledger entries.
    var studentId = Guid.NewGuid();
    var orderId = Guid.NewGuid();
    var account = LoyaltyAccount.Create(studentId).Value;
    account.Earn(500, "Order", Guid.NewGuid(), null, Now);
    var redeemed = account.Redeem(500, "Order", orderId, "reward", Now).Value;
    var refunded = account.Refund(500, "Order", orderId, "cancel refund", Now).Value;

    // Act
    await using var context = NewContext();
    context.LoyaltyTransactions.AddRange(redeemed, refunded);
    await context.SaveChangesAsync();

    // Assert
    await using var verify = NewContext();
    (await verify.LoyaltyTransactions.CountAsync()).Should().Be(2);
  }

  [Fact]
  public async Task Given_StoredTransactions_When_GetRecent_Then_NewestFirstAndBounded()
  {
    // Arrange
    var studentId = Guid.NewGuid();
    await using (var seed = NewContext())
    {
      var account = LoyaltyAccount.Create(studentId).Value;
      for (var i = 0; i < 5; i++)
      {
        var tx = account.Earn(10, "Order", Guid.NewGuid(), $"earn {i}", Now.AddMinutes(i)).Value;
        seed.LoyaltyTransactions.Add(tx);
      }

      await seed.SaveChangesAsync();
    }

    await using var context = NewContext();

    // Act
    var recent = await new SqliteLoyaltyRepository(context).GetRecentTransactionsAsync(studentId, 3);

    // Assert
    recent.Should().HaveCount(3);
    recent.Should().BeInDescendingOrder(t => t.CreatedAtUtc);
    recent[0].Description.Should().Be("earn 4");
  }
}

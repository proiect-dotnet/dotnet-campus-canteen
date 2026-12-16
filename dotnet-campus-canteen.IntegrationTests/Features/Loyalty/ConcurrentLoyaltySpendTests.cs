using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Infrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Features.Loyalty;

/// <summary>
/// Proves two concurrent redemptions cannot spend the same loyalty balance twice. The guarantee is
/// the LoyaltyAccount.Version optimistic-concurrency token (bumped by CampusCanteenDbContext): two
/// contexts load the account at Version 0, both redeem in memory, the first save wins (Version 0 ->
/// 1) and the second save's UPDATE ... WHERE Version = 0 affects zero rows, which EF surfaces as
/// DbUpdateConcurrencyException. One private in-memory connection, no timing — deterministic.
/// </summary>
public sealed class ConcurrentLoyaltySpendTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public ConcurrentLoyaltySpendTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private CampusCanteenDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CampusCanteenDbContext>().UseSqlite(_connection).Options);

    [Fact]
    public async Task Given_TwoRedemptionsForTheSameBalance_When_SavedConcurrently_Then_OnlyOneSucceedsAndBalanceNeverGoesNegative()
    {
        // Arrange: one student, balance = 250 (enough for exactly ONE REWARD_5RON = 250 points).
        var studentId = Guid.NewGuid();
        await using (var seed = NewContext())
        {
            var account = LoyaltyAccount.Create(studentId).Value;
            account.Earn(250, "Seed", Guid.NewGuid(), "seed", DateTimeOffset.UtcNow);
            seed.LoyaltyAccounts.Add(account);
            await seed.SaveChangesAsync();
        }

        // Two independent contexts both load the account at Version 0 (the two concurrent requests).
        await using var contextA = NewContext();
        await using var contextB = NewContext();
        var accountA = await contextA.LoyaltyAccounts.SingleAsync(a => a.StudentId == studentId);
        var accountB = await contextB.LoyaltyAccounts.SingleAsync(a => a.StudentId == studentId);

        var orderA = Guid.NewGuid();
        var orderB = Guid.NewGuid();
        var redeemA = accountA.Redeem(250, "Order", orderA, "A", DateTimeOffset.UtcNow);
        var redeemB = accountB.Redeem(250, "Order", orderB, "B", DateTimeOffset.UtcNow);
        redeemA.IsSuccess.Should().BeTrue();
        redeemB.IsSuccess.Should().BeTrue();
        contextA.LoyaltyTransactions.Add(redeemA.Value);
        contextB.LoyaltyTransactions.Add(redeemB.Value);

        // Act: the first save wins; the second must fail the Version check.
        await contextA.SaveChangesAsync();
        var act = () => contextB.SaveChangesAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();

        await using var verify = NewContext();
        var finalAccount = await verify.LoyaltyAccounts.SingleAsync(a => a.StudentId == studentId);
        finalAccount.PointsBalance.Should().Be(0, "exactly one redemption of 250 should have applied, never negative");
        finalAccount.Version.Should().Be(1, "only one modification committed");
        (await verify.LoyaltyTransactions.CountAsync(t => t.TransactionType == LoyaltyTransactionType.Redeemed))
            .Should().Be(1);
    }

    [Fact]
    public async Task ConcurrencyConflict_error_maps_to_409()
    {
        // The unit of work turns the DbUpdateConcurrencyException into a ConcurrencyConflict error;
        // confirm that code maps to HTTP 409 so the losing checkout returns Conflict, not 500.
        new Domain.Common.Error("ConcurrencyConflict", "x").GetKind().Should().Be(ErrorKind.Conflict);
    }

}

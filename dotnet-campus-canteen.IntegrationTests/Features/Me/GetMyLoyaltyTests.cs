using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Features.Me.GetMyLoyalty;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

/// <summary>
/// GET /api/v2/me/loyalty: the signed-in student sees their own balance/tier/catalog/ledger; an
/// anonymous caller is refused (401); the ledger is newest-first and bounded. The student is
/// resolved from the token, so no student id is ever supplied by the client.
/// </summary>
public class GetMyLoyaltyTests : MeTestBase
{
    [Fact]
    public async Task Given_StudentWithNoAccount_When_GettingLoyalty_Then_ReturnsZeroBalanceBronzeWithCatalog()
    {
        // Arrange
        var client = StudentClientFor("loyalty-user-1");
        await CreateProfileAsync(client, "0711000001");

        // Act
        var response = await client.GetAsync("/api/v2/me/loyalty");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMyLoyaltyResponse>();
        body!.PointsBalance.Should().Be(0);
        body.LifetimeEarnedPoints.Should().Be(0);
        body.Tier.Should().Be(LoyaltyTier.Bronze);
        body.EffectiveMultiplier.Should().Be(1.0m);
        body.NextTierThreshold.Should().Be(1000);
        body.Rewards.Should().Contain(r => r.Code == "REWARD_10RON" && r.CostPoints == 500 && r.DiscountRon == 10m);
        body.Transactions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_StudentWithLedger_When_GettingLoyalty_Then_ReturnsBalanceTierAndNewestFirstLedger()
    {
        // Arrange: seed an account with lifetime 1200 (Silver) and a few ledger entries.
        var client = StudentClientFor("loyalty-user-2");
        var studentId = await CreateProfileAsync(client, "0711000002");

        using (var scope = CreateDbScope())
        {
            var account = LoyaltyAccount.Create(studentId).Value;
            var earn = account.Earn(1200, "Order", Guid.NewGuid(), "old pickup", DateTimeOffset.UtcNow.AddDays(-2)).Value;
            var redeem = account.Redeem(500, "Order", Guid.NewGuid(), "reward", DateTimeOffset.UtcNow.AddDays(-1)).Value;
            scope.Db.LoyaltyAccounts.Add(account);
            scope.Db.LoyaltyTransactions.Add(earn);
            scope.Db.LoyaltyTransactions.Add(redeem);
            await scope.Db.SaveChangesAsync();
        }

        // Act
        var response = await client.GetAsync("/api/v2/me/loyalty");

        // Assert
        var body = await response.Content.ReadFromJsonAsync<GetMyLoyaltyResponse>();
        body!.PointsBalance.Should().Be(700); // 1200 earned - 500 redeemed
        body.LifetimeEarnedPoints.Should().Be(1200);
        body.Tier.Should().Be(LoyaltyTier.Silver);
        body.EffectiveMultiplier.Should().Be(1.2m);
        body.NextTierThreshold.Should().Be(2500);
        body.Transactions.Should().HaveCount(2);
        body.Transactions.Should().BeInDescendingOrder(t => t.CreatedAtUtc);
    }

    [Fact]
    public async Task Given_AnonymousCaller_When_GettingLoyalty_Then_401()
    {
        // Act: no auth header at all.
        var response = await Client.GetAsync("/api/v2/me/loyalty");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

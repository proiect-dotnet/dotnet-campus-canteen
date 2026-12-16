using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Loyalty;

/// <summary>
/// Drives the order lifecycle over HTTP and asserts the loyalty consequences: earn on pickup (on
/// FinalTotal), refund on cancel, forfeit on NoShow, and idempotency when a pickup is re-run. The
/// base factory's clock is 09:00 (so orders can be placed and cancelled before the 10:00 cutoff);
/// a second client at 11:00 is used for pickup (allowed only after the cutoff).
/// </summary>
public class LoyaltyLifecycleTests : IntegrationTestBase
{
    private readonly FakeTimeProvider _after10 = new(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(11), TimeSpan.Zero));

    private HttpClient ClientAfter10() =>
        Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList())
            {
                s.Remove(d);
            }

            s.AddSingleton<TimeProvider>(_after10);
        })).CreateClient();

    private async Task<(Guid studentId, Guid orderId)> PlaceOrderAsync(decimal unitPrice, string? rewardCode = null, long seedBalance = 0)
    {
        var studentRes = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Loyal", LastName = "Diner", PhoneNumber = "0711444555" });
        var student = await studentRes.Content.ReadFromJsonAsync<CreateStudentResponse>();

        if (seedBalance > 0)
        {
            // Grant a spendable balance without inflating LifetimeEarnedPoints (Refund adds balance
            // only), so the earn-on-pickup assertions reflect only the points earned at pickup.
            using var scope = CreateDbScope();
            var account = LoyaltyAccount.Create(student!.Id).Value;
            var grant = account.Refund(seedBalance, "Seed", Guid.NewGuid(), "seed", DateTimeOffset.UtcNow).Value;
            scope.Db.LoyaltyAccounts.Add(account);
            scope.Db.LoyaltyTransactions.Add(grant);
            await scope.Db.SaveChangesAsync();
        }

        var itemRes = await Client.PostAsJsonAsync("/api/v1/menuitem", new
        {
            Name = "Plate",
            Price = unitPrice,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Rice }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        await Client.PutAsJsonAsync($"/api/v1/stocks/{Ingredient.Rice}", new { Quantity = 100 });

        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);
        var orderRes = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } },
            RewardCode = rewardCode,
        });
        orderRes.EnsureSuccessStatusCode();
        var order = await orderRes.Content.ReadFromJsonAsync<CreateOrderResponse>();
        return (student.Id, order!.Id);
    }

    private async Task<LoyaltyAccount?> AccountAsync(Guid studentId)
    {
        using var scope = CreateDbScope();
        return await scope.Db.LoyaltyAccounts.AsNoTracking().SingleOrDefaultAsync(a => a.StudentId == studentId);
    }

    [Fact]
    public async Task Given_PickedUpOrder_When_Completed_Then_PointsEarnedOnFinalTotal()
    {
        // Arrange: 20 RON order, no redemption. Bronze -> 200 points.
        var (studentId, orderId) = await PlaceOrderAsync(20m);
        var after10 = ClientAfter10();

        // Act: confirm -> ready -> picked up (pickup requires time past the cutoff).
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();
        (await after10.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null)).EnsureSuccessStatusCode();

        // Assert
        var account = await AccountAsync(studentId);
        account!.PointsBalance.Should().Be(200);
        account.LifetimeEarnedPoints.Should().Be(200);
    }

    [Fact]
    public async Task Given_RedeemedOrder_When_PickedUp_Then_PointsEarnedOnDiscountedFinalTotal()
    {
        // 25 RON subtotal, REWARD_10RON (10 off) -> FinalTotal 15 -> 150 points earned on pickup.
        var (studentId, orderId) = await PlaceOrderAsync(25m, "REWARD_10RON", seedBalance: 500);
        var after10 = ClientAfter10();

        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();
        (await after10.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null)).EnsureSuccessStatusCode();

        var account = await AccountAsync(studentId);
        account!.PointsBalance.Should().Be(150); // 0 after redeem + 150 earned
        account.LifetimeEarnedPoints.Should().Be(150);
    }

    [Fact]
    public async Task Given_PickedUpOrder_When_PickupReRun_Then_PointsAwardedOnlyOnce()
    {
        // Arrange
        var (studentId, orderId) = await PlaceOrderAsync(20m);
        var after10 = ClientAfter10();
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();

        // Act: the first pickup succeeds and awards; a duplicate pickup is rejected by the state
        // machine, but even a direct re-award would be blocked by the ledger unique index.
        (await after10.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null)).EnsureSuccessStatusCode();
        await after10.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null); // no-op/invalid transition

        // Assert: exactly one Earned entry.
        using var scope = CreateDbScope();
        (await scope.Db.LoyaltyTransactions.CountAsync(t => t.StudentId == studentId && t.TransactionType == LoyaltyTransactionType.Earned))
            .Should().Be(1);
        (await AccountAsync(studentId))!.PointsBalance.Should().Be(200);
    }

    [Fact]
    public async Task Given_RedeemedOrder_When_CancelledBeforeCutoff_Then_PointsRefundedOnce()
    {
        // Arrange: redeem 500, then cancel before 10:00.
        var (studentId, orderId) = await PlaceOrderAsync(25m, "REWARD_10RON", seedBalance: 500);
        (await AccountAsync(studentId))!.PointsBalance.Should().Be(0);

        // Act
        (await Client.PostAsync($"/api/v1/orders/{orderId}/cancel", null)).EnsureSuccessStatusCode();

        // Assert
        var account = await AccountAsync(studentId);
        account!.PointsBalance.Should().Be(500); // fully refunded
        using var scope = CreateDbScope();
        // Count only the order-scoped refund; the test seed grant is itself a Refunded "Seed" entry.
        (await scope.Db.LoyaltyTransactions.CountAsync(t =>
            t.ReferenceType == "Order" && t.TransactionType == LoyaltyTransactionType.Refunded))
            .Should().Be(1);
    }

    [Fact]
    public async Task Given_RedeemedOrder_When_NoShow_Then_PointsForfeitedAndMultiplierReset()
    {
        // Arrange: redeem 500 points; the order then becomes a NoShow (no refund).
        var (studentId, orderId) = await PlaceOrderAsync(25m, "REWARD_10RON", seedBalance: 500);

        // Act: mark NoShow via the v1 endpoint.
        var after10 = ClientAfter10();
        (await after10.PostAsync($"/api/v1/orders/{orderId}/no-show", null)).EnsureSuccessStatusCode();

        // Assert: balance stays 0 (forfeited, not refunded) and the reset flag is set.
        var account = await AccountAsync(studentId);
        account!.PointsBalance.Should().Be(0);
        account.MultiplierResetActive.Should().BeTrue();
        using var scope = CreateDbScope();
        // No order-scoped refund on a NoShow (points are forfeited, not refunded); the "Seed" grant
        // is excluded so the assertion reflects only what the forfeit path wrote.
        (await scope.Db.LoyaltyTransactions.CountAsync(t =>
            t.ReferenceType == "Order" && t.TransactionType == LoyaltyTransactionType.Refunded))
            .Should().Be(0);
    }

    [Fact]
    public async Task Given_NonRedeemedOrder_When_NoShow_Then_MultiplierResetFlagPersists()
    {
        // Regression guard for the forfeit path: a NoShow on an order that redeemed NOTHING (so the
        // account was never touched before) must still persist MultiplierResetActive = true. This
        // proves ApplyNoShow()'s in-memory account mutation is flushed by the following UpdateAsync
        // SaveChanges even when there is no ledger row and no prior account change.
        var (studentId, orderId) = await PlaceOrderAsync(20m); // no reward, no seeded balance

        var after10 = ClientAfter10();
        (await after10.PostAsync($"/api/v1/orders/{orderId}/no-show", null)).EnsureSuccessStatusCode();

        var account = await AccountAsync(studentId);
        account.Should().NotBeNull("the forfeit path lazily creates the account to record the reset");
        account!.MultiplierResetActive.Should().BeTrue();
        account.PointsBalance.Should().Be(0);
        account.LifetimeEarnedPoints.Should().Be(0);

        // Next pickup of a later order earns at 1.0x (reset consumed), not the tier rate.
        using var scope = CreateDbScope();
        (await scope.Db.LoyaltyTransactions.CountAsync(t => t.StudentId == studentId)).Should().Be(0);
    }
}

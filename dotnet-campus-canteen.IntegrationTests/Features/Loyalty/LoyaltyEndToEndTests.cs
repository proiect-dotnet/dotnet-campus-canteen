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
/// Full multi-order loyalty journeys over the HTTP surface for ONE student, chaining earn then
/// redeem then the terminal case:
///   earn -> redeem -> cancel-refund  (redeemed points come back)
///   earn -> redeem -> noshow-forfeit (redeemed points are lost)
/// A fake TimeProvider at 11:00 crosses the 10:00 cutoff so pickup/no-show are allowed while order
/// creation and cancellation happen under the base 09:00 clock. This is the Wave 3 end-to-end gate.
/// </summary>
public class LoyaltyEndToEndTests : IntegrationTestBase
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

    private async Task<Guid> CreateStudentAsync()
    {
        var res = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "E2E", LastName = "Loyalty", PhoneNumber = "0711999000" });
        return (await res.Content.ReadFromJsonAsync<CreateStudentResponse>())!.Id;
    }

    private async Task<Guid> CreateItemAsync(decimal price)
    {
        var res = await Client.PostAsJsonAsync("/api/v1/menuitem", new
        {
            Name = "Plate",
            Price = price,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Rice }
        });
        var item = await res.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        await Client.PutAsJsonAsync($"/api/v1/stocks/{Ingredient.Rice}", new { Quantity = 1000 });
        return item!.Id;
    }

    private async Task<CreateOrderResponse> PlaceAsync(Guid studentId, Guid itemId, string? rewardCode = null)
    {
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);
        var res = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = studentId,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = itemId, Quantity = 1 } },
            RewardCode = rewardCode,
        });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<CreateOrderResponse>())!;
    }

    private async Task PickUpAsync(Guid orderId, HttpClient after10)
    {
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await Client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();
        (await after10.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null)).EnsureSuccessStatusCode();
    }

    private async Task<LoyaltyAccount?> AccountAsync(Guid studentId)
    {
        using var scope = CreateDbScope();
        return await scope.Db.LoyaltyAccounts.AsNoTracking().SingleOrDefaultAsync(a => a.StudentId == studentId);
    }

    [Fact]
    public async Task Journey_Earn_Then_Redeem_Then_CancelRefund()
    {
        // Arrange
        var studentId = await CreateStudentAsync();
        var itemId = await CreateItemAsync(50m); // 50 RON -> 500 points at Bronze
        var after10 = ClientAfter10();

        // 1) EARN: place a plain order and pick it up -> 500 points.
        var earnOrder = await PlaceAsync(studentId, itemId);
        await PickUpAsync(earnOrder.Id, after10);
        (await AccountAsync(studentId))!.PointsBalance.Should().Be(500);

        // 2) REDEEM: place a second order spending REWARD_10RON (500 points, 10 RON off).
        var redeemOrder = await PlaceAsync(studentId, itemId, "REWARD_10RON");
        redeemOrder.DiscountAmount.Should().Be(10m);
        redeemOrder.PointsRedeemed.Should().Be(500);
        (await AccountAsync(studentId))!.PointsBalance.Should().Be(0);

        // 3) CANCEL before cutoff -> redeemed points refunded.
        (await Client.PostAsync($"/api/v1/orders/{redeemOrder.Id}/cancel", null)).EnsureSuccessStatusCode();

        // Assert: balance back to 500; ledger shows earned + redeemed + refunded.
        var account = await AccountAsync(studentId);
        account!.PointsBalance.Should().Be(500);
        account.LifetimeEarnedPoints.Should().Be(500, "a refund restores balance but never the lifetime total");

        using var scope = CreateDbScope();
        var ledger = await scope.Db.LoyaltyTransactions.AsNoTracking()
            .Where(t => t.StudentId == studentId)
            .ToListAsync();
        ledger.Count(t => t.TransactionType == LoyaltyTransactionType.Earned).Should().Be(1);
        ledger.Count(t => t.TransactionType == LoyaltyTransactionType.Redeemed).Should().Be(1);
        ledger.Count(t => t.TransactionType == LoyaltyTransactionType.Refunded).Should().Be(1);
    }

    [Fact]
    public async Task Journey_Earn_Then_Redeem_Then_NoShowForfeit()
    {
        // Arrange
        var studentId = await CreateStudentAsync();
        var itemId = await CreateItemAsync(50m);
        var after10 = ClientAfter10();

        // 1) EARN 500 points.
        var earnOrder = await PlaceAsync(studentId, itemId);
        await PickUpAsync(earnOrder.Id, after10);
        (await AccountAsync(studentId))!.PointsBalance.Should().Be(500);

        // 2) REDEEM 500 points on a second order.
        var redeemOrder = await PlaceAsync(studentId, itemId, "REWARD_10RON");
        (await AccountAsync(studentId))!.PointsBalance.Should().Be(0);

        // 3) NO-SHOW the redeemed order -> points forfeited (not refunded), multiplier reset.
        (await after10.PostAsync($"/api/v1/orders/{redeemOrder.Id}/no-show", null)).EnsureSuccessStatusCode();

        // Assert: balance stays 0 (forfeited), reset flag set, and NO refund row was written.
        var account = await AccountAsync(studentId);
        account!.PointsBalance.Should().Be(0);
        account.MultiplierResetActive.Should().BeTrue();

        using var scope = CreateDbScope();
        var ledger = await scope.Db.LoyaltyTransactions.AsNoTracking()
            .Where(t => t.StudentId == studentId)
            .ToListAsync();
        ledger.Count(t => t.TransactionType == LoyaltyTransactionType.Refunded).Should().Be(0);
        ledger.Count(t => t.TransactionType == LoyaltyTransactionType.Redeemed).Should().Be(1);
    }
}

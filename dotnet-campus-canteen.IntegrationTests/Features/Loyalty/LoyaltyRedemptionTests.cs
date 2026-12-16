using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Tests.Features.Loyalty;

/// <summary>
/// End-to-end redemption over the v1 order surface: a seeded loyalty balance is debited atomically
/// with order creation, the payment/total reflect the discount, and the response echoes the
/// redemption. Also covers insufficient-points and unknown-code rejection and the FinalTotal >= 0
/// clamp. The v1 /api/v1/orders endpoint is anonymous, so the test drives it directly and seeds the
/// loyalty account for the chosen student id.
/// </summary>
public class LoyaltyRedemptionTests : IntegrationTestBase
{
    private async Task<(Guid studentId, Guid menuItemId)> SeedStudentAndItemAsync(decimal unitPrice)
    {
        var studentRes = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Loyal", LastName = "Student", PhoneNumber = "0711222333" });
        var student = await studentRes.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemRes = await Client.PostAsJsonAsync("/api/v1/menuitem", new
        {
            Name = "Soup",
            Price = unitPrice,
            Currency = Currency.RON,
            Ingredients = new[] { Ingredient.Tomato }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();
        await Client.PutAsJsonAsync($"/api/v1/stocks/{Ingredient.Tomato}", new { Quantity = 100 });

        return (student!.Id, item!.Id);
    }

    private async Task SeedBalanceAsync(Guid studentId, long balance)
    {
        // Grant a spendable balance without inflating LifetimeEarnedPoints (Refund adds balance only),
        // so tier/lifetime assertions in redemption tests reflect only what the test intends.
        using var scope = CreateDbScope();
        var account = LoyaltyAccount.Create(studentId).Value;
        var grant = account.Refund(balance, "Seed", Guid.NewGuid(), "test seed", DateTimeOffset.UtcNow).Value;
        scope.Db.LoyaltyAccounts.Add(account);
        scope.Db.LoyaltyTransactions.Add(grant);
        await scope.Db.SaveChangesAsync();
    }

    private static object OrderBody(Guid studentId, Guid menuItemId, string? rewardCode, int quantity = 1)
    {
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);
        return new
        {
            StudentId = studentId,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = quantity } },
            RewardCode = rewardCode,
        };
    }

    [Fact]
    public async Task Given_SufficientBalance_When_OrderingWithReward_Then_PointsDebitedAndTotalDiscounted()
    {
        // Arrange: 25 RON subtotal, 500-point balance, redeem REWARD_10RON (500 pts -> 10 RON off).
        var (studentId, menuItemId) = await SeedStudentAndItemAsync(25m);
        await SeedBalanceAsync(studentId, 500);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderBody(studentId, menuItemId, "REWARD_10RON"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.DiscountAmount.Should().Be(10m);
        order.PointsRedeemed.Should().Be(500);
        order.Total.Value.Should().Be(25m); // subtotal unchanged

        using var scope = CreateDbScope();
        var account = await scope.Db.LoyaltyAccounts.SingleAsync(a => a.StudentId == studentId);
        account.PointsBalance.Should().Be(0);
        var ledger = await scope.Db.LoyaltyTransactions.SingleAsync(t => t.TransactionType == LoyaltyTransactionType.Redeemed);
        ledger.PointsDelta.Should().Be(-500);
        var payment = await scope.Db.Payments.SingleAsync(p => p.OrderId == order.Id);
        payment.AmountMinorUnits.Should().Be(1500); // 15.00 RON net = 1500 bani
    }

    [Fact]
    public async Task Given_InsufficientBalance_When_OrderingWithReward_Then_400AndNoOrderCreated()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndItemAsync(25m);
        await SeedBalanceAsync(studentId, 499); // one short of REWARD_10RON

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderBody(studentId, menuItemId, "REWARD_10RON"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Not enough loyalty points");

        using var scope = CreateDbScope();
        (await scope.Db.Orders.CountAsync()).Should().Be(0);
        (await scope.Db.LoyaltyAccounts.SingleAsync(a => a.StudentId == studentId)).PointsBalance.Should().Be(499);
    }

    [Fact]
    public async Task Given_UnknownRewardCode_When_Ordering_Then_400()
    {
        var (studentId, menuItemId) = await SeedStudentAndItemAsync(25m);
        await SeedBalanceAsync(studentId, 5000);

        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderBody(studentId, menuItemId, "REWARD_NOPE"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("does not exist");
    }

    [Fact]
    public async Task Given_DiscountExceedsSubtotal_When_Ordering_Then_FinalTotalClampedToZero()
    {
        // Arrange: 15 RON subtotal, redeem REWARD_20RON (20 RON off) -> net 0, still pays 1000 points.
        var (studentId, menuItemId) = await SeedStudentAndItemAsync(15m);
        await SeedBalanceAsync(studentId, 1000);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderBody(studentId, menuItemId, "REWARD_20RON"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.DiscountAmount.Should().Be(20m);
        order.PointsRedeemed.Should().Be(1000);

        using var scope = CreateDbScope();
        var payment = await scope.Db.Payments.SingleAsync(p => p.OrderId == order.Id);
        payment.AmountMinorUnits.Should().Be(0); // FinalTotal clamped to 0
        (await scope.Db.LoyaltyAccounts.SingleAsync(a => a.StudentId == studentId)).PointsBalance.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoRewardCode_When_Ordering_Then_NoRedemptionAndFullTotalCharged()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndItemAsync(25m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderBody(studentId, menuItemId, null));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.DiscountAmount.Should().Be(0m);
        order.PointsRedeemed.Should().Be(0);

        using var scope = CreateDbScope();
        var payment = await scope.Db.Payments.SingleAsync(p => p.OrderId == order.Id);
        payment.AmountMinorUnits.Should().Be(2500);
        (await scope.Db.LoyaltyTransactions.CountAsync()).Should().Be(0);
    }
}

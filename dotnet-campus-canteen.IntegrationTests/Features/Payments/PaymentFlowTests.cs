// Features/Payments/PaymentFlowTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Features.Reports.GetDailyReport;
using dotnet_campus_canteen.Tests.Infrastructure;

namespace dotnet_campus_canteen.Tests.Features.Payments;

public class PaymentFlowTests : IntegrationTestBase
{
    // A menu item with one ingredient (Bun) so a line of quantity N reserves N buns, letting us
    // assert stock deduction and restock precisely.
    private async Task<(Guid studentId, Guid menuItemId)> SeedStudentMenuItemAndStockAsync(int bunStock = 50)
    {
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Bun Item", Price = 5.00m, Currency = Currency.RON, Ingredients = new[] { Ingredient.Bun } });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        using var scope = Factory.Services.CreateScope();
        var stockRepo = scope.ServiceProvider.GetRequiredService<IStockRepository>();
        await stockRepo.SetStockAsync(Ingredient.Bun, bunStock);

        return (student!.Id, item!.Id);
    }

    private static object OrderRequest(Guid studentId, Guid menuItemId, int quantity, PaymentMethod method)
    {
        var start = DateTime.UtcNow.AddHours(1);
        return new
        {
            StudentId = studentId,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = quantity } },
            PaymentMethod = method,
        };
    }

    private async Task<int> GetBunStockAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var stockRepo = scope.ServiceProvider.GetRequiredService<IStockRepository>();
        var stocks = await stockRepo.GetAllStocksAsync();
        return stocks.GetValueOrDefault(Ingredient.Bun);
    }

    [Fact]
    public async Task Given_CashPayment_When_CreateOrder_Then_PlacedWithCashDuePaymentStockDeductedAndVisibleToKitchen()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentMenuItemAndStockAsync();

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderRequest(studentId, menuItemId, 2, PaymentMethod.Cash));

        // Assert HTTP + body
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(OrderStatus.Placed);
        body.PaymentMethod.Should().Be(PaymentMethod.Cash);
        body.PaymentReference.Should().BeNull();
        body.PaymentClientSecret.Should().BeNull();

        // Assert DB state
        using (var dbScope = CreateDbScope())
        {
            var order = await dbScope.Db.Orders.FindAsync(body.Id);
            order!.Status.Should().Be(OrderStatus.Placed);

            var payment = await dbScope.Db.Payments.FirstOrDefaultAsync(p => p.OrderId == body.Id);
            payment.Should().NotBeNull();
            payment!.Method.Should().Be(PaymentMethod.Cash);
            payment.Status.Should().Be(PaymentStatus.CashDue);
            payment.ProviderReference.Should().BeNull();
        }

        (await GetBunStockAsync()).Should().Be(48); // 50 - 2

        // Visible to kitchen immediately.
        var kitchen = await Client.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v1/orders");
        kitchen.Should().ContainSingle(o => o.Id == body.Id);
    }

    [Fact]
    public async Task Given_CardPayment_When_CreateOrder_Then_AwaitingPaymentWithPendingPaymentStockDeductedAndHiddenFromKitchen()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentMenuItemAndStockAsync();

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", OrderRequest(studentId, menuItemId, 2, PaymentMethod.Card));

        // Assert HTTP + body
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        body!.Status.Should().Be(OrderStatus.AwaitingPayment);
        body.PaymentMethod.Should().Be(PaymentMethod.Card);
        body.PaymentReference.Should().NotBeNullOrEmpty();

        // Assert DB state: card payment is Pending, carries the provider reference.
        using (var dbScope = CreateDbScope())
        {
            var payment = await dbScope.Db.Payments.FirstOrDefaultAsync(p => p.OrderId == body.Id);
            payment!.Method.Should().Be(PaymentMethod.Card);
            payment.Status.Should().Be(PaymentStatus.Pending);
            payment.ProviderReference.Should().Be(body.PaymentReference);
        }

        // Stock is still reserved at submission for a card order.
        (await GetBunStockAsync()).Should().Be(48);

        // Not visible to the kitchen while AwaitingPayment.
        var kitchenBefore = await Client.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v1/orders");
        kitchenBefore.Should().NotContain(o => o.Id == body.Id);

        // Act: confirm the payment.
        var confirmResponse = await Client.PostAsync($"/api/v1/payments/orders/{body.Id}/confirm", content: null);

        // Assert: order Placed, payment Succeeded, now visible to kitchen.
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmBody = await confirmResponse.Content.ReadFromJsonAsync<ConfirmPaymentResponse>();
        confirmBody!.OrderStatus.Should().Be(OrderStatus.Placed);
        confirmBody.PaymentStatus.Should().Be(PaymentStatus.Succeeded);

        using (var dbScope = CreateDbScope())
        {
            var order = await dbScope.Db.Orders.FindAsync(body.Id);
            order!.Status.Should().Be(OrderStatus.Placed);
            var payment = await dbScope.Db.Payments.FirstOrDefaultAsync(p => p.OrderId == body.Id);
            payment!.Status.Should().Be(PaymentStatus.Succeeded);
        }

        var kitchenAfter = await Client.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v1/orders");
        kitchenAfter.Should().ContainSingle(o => o.Id == body.Id);
    }

    [Fact]
    public async Task Given_CardPaymentThatFails_When_Failing_Then_OrderCancelledAndStockRestored()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentMenuItemAndStockAsync();
        var createResponse = await Client.PostAsJsonAsync("/api/v1/orders", OrderRequest(studentId, menuItemId, 3, PaymentMethod.Card));
        var body = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
        body!.Status.Should().Be(OrderStatus.AwaitingPayment);
        (await GetBunStockAsync()).Should().Be(47); // 50 - 3 reserved

        // Act: payment fails.
        var failResponse = await Client.PostAsync($"/api/v1/payments/orders/{body.Id}/fail", content: null);

        // Assert HTTP + DB: order cancelled, stock returned to 50.
        failResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var dbScope = CreateDbScope())
        {
            var order = await dbScope.Db.Orders.FindAsync(body.Id);
            order!.Status.Should().Be(OrderStatus.Cancelled);
            var payment = await dbScope.Db.Payments.FirstOrDefaultAsync(p => p.OrderId == body.Id);
            payment!.Status.Should().Be(PaymentStatus.Failed);
        }

        (await GetBunStockAsync()).Should().Be(50);
    }

    [Fact]
    public async Task Given_AwaitingPaymentCardOrder_When_GettingDailyReport_Then_RevenueIsZeroUntilConfirmed()
    {
        // Arrange: a card order today, left AwaitingPayment.
        var (studentId, menuItemId) = await SeedStudentMenuItemAndStockAsync();
        var createResponse = await Client.PostAsJsonAsync("/api/v1/orders", OrderRequest(studentId, menuItemId, 2, PaymentMethod.Card));
        var body = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
        body!.Status.Should().Be(OrderStatus.AwaitingPayment);

        var reportDate = DateOnly.FromDateTime(body.PickupWindow.Start);

        // Act + Assert: before confirmation revenue excludes the unpaid card order.
        var before = await Client.GetFromJsonAsync<GetDailyReportResponse>($"/api/v1/reports/daily?date={reportDate:yyyy-MM-dd}");
        before!.TotalRevenue.Should().Be(0m);

        // Confirm payment.
        var confirmResponse = await Client.PostAsync($"/api/v1/payments/orders/{body.Id}/confirm", content: null);
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // After confirmation the order is Placed and its 2 * 5.00 RON counts.
        var after = await Client.GetFromJsonAsync<GetDailyReportResponse>($"/api/v1/reports/daily?date={reportDate:yyyy-MM-dd}");
        after!.TotalRevenue.Should().Be(10m);
    }
}

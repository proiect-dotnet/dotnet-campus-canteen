// Features/Orders/AwaitingPaymentVisibilityTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;

namespace dotnet_campus_canteen.Tests.Features.Orders;

/// <summary>
/// Wave 1 Task 1.2: unpaid card orders (AwaitingPayment) must be invisible to the kitchen board
/// and must not consume operational resources, while still reserving their pickup slot. Cash
/// orders (created as Placed) behave exactly as before.
/// </summary>
public class AwaitingPaymentVisibilityTests : IntegrationTestBase
{
    private async Task<(Guid studentId, Guid menuItemId)> SeedStudentAndMenuItemAsync()
    {
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Test Item", Price = 5.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        return (student!.Id, item!.Id);
    }

    // The HTTP CreateOrder surface only creates Cash orders (the payment request surface is a later
    // wave), so a card order is seeded through the domain straight into the database.
    private async Task<Guid> SeedCardOrderAsync(Guid studentId, Guid menuItemId, PickupWindow window)
    {
        var line = OrderLine.Create(Guid.NewGuid(), menuItemId, 1, new Price(5.00m, Currency.EUR)).Value;
        var order = Order.Create(Guid.NewGuid(), studentId, window, [line], PaymentMethod.Card).Value;
        order.Status.Should().Be(OrderStatus.AwaitingPayment);

        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Add(order);
        await dbScope.Db.SaveChangesAsync();
        return order.Id;
    }

    private static PickupWindow FutureWindow(int slotOffset = 0)
    {
        // A valid 15-minute window on a future day (past the 10:00 same-day cutoff concern) within
        // the default 11:00-15:00 service hours.
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12).AddMinutes(15 * slotOffset);
        return PickupWindow.Create(start, start.AddMinutes(15)).Value;
    }

    [Fact]
    public async Task Given_CashOrder_When_GetKitchenOrders_Then_OrderAppearsImmediately()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var window = FutureWindow();
        var createResponse = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = studentId,
            PickupWindow = new { window.Start, window.End },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
        created!.Status.Should().Be(OrderStatus.Placed);

        // Act
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        body!.Select(o => o.Id).Should().ContainSingle().Which.Should().Be(created.Id);
        body![0].Status.Should().Be(OrderStatus.Placed);

        using var dbScope = CreateDbScope();
        dbScope.Db.Orders.Count().Should().Be(1);
    }

    [Fact]
    public async Task Given_CardOrder_When_GetKitchenOrders_Then_OrderIsHiddenUntilPaymentConfirmed()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var cardOrderId = await SeedCardOrderAsync(studentId, menuItemId, FutureWindow());

        // Act - kitchen board must not see an AwaitingPayment order
        var hiddenResponse = await Client.GetAsync("/api/v1/orders");

        // Assert
        hiddenResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var hiddenBody = await hiddenResponse.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        hiddenBody.Should().NotBeNull();
        hiddenBody!.Should().NotContain(o => o.Id == cardOrderId);
        hiddenBody.Should().BeEmpty();

        // The order is still persisted as AwaitingPayment (hidden, not deleted).
        using (var dbScope = CreateDbScope())
        {
            var persisted = await dbScope.Db.Orders.FirstAsync(o => o.Id == cardOrderId);
            persisted.Status.Should().Be(OrderStatus.AwaitingPayment);
        }

        // Arrange - confirm payment, moving the order into Placed.
        using (var dbScope = CreateDbScope())
        {
            var order = await dbScope.Db.Orders.FirstAsync(o => o.Id == cardOrderId);
            order.ConfirmPayment().IsSuccess.Should().BeTrue();
            await dbScope.Db.SaveChangesAsync();
        }

        // Act - after ConfirmPayment the order appears on the kitchen board.
        var visibleResponse = await Client.GetAsync("/api/v1/orders");

        // Assert
        visibleResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var visibleBody = await visibleResponse.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        visibleBody!.Select(o => o.Id).Should().ContainSingle().Which.Should().Be(cardOrderId);
        visibleBody![0].Status.Should().Be(OrderStatus.Placed);

        using (var dbScope = CreateDbScope())
        {
            var persisted = await dbScope.Db.Orders.FirstAsync(o => o.Id == cardOrderId);
            persisted.Status.Should().Be(OrderStatus.Placed);
        }
    }

    [Fact]
    public async Task Given_WindowCrowdedByAwaitingPaymentOrders_When_CreateOrder_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange - fill a window to the default capacity of 20 with AwaitingPayment card orders.
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var window = FutureWindow();
        for (int i = 0; i < 20; i++)
        {
            await SeedCardOrderAsync(studentId, menuItemId, window);
        }

        // Act - a new cash order for the same window must be blocked exactly as 20 Placed orders would.
        var response = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = studentId,
            PickupWindow = new { window.Start, window.End },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadAsStringAsync();
        error.Should().Contain("Pickup window is too crowded");

        using var dbScope = CreateDbScope();
        // No new order was persisted: the 20 AwaitingPayment reservations remain, nothing added.
        dbScope.Db.Orders.Count().Should().Be(20);
        dbScope.Db.Orders.Count(o => o.Status == OrderStatus.AwaitingPayment).Should().Be(20);
    }
}

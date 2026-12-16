// Features/EndToEnd/FullProductFlowTests.cs
using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Features.Admin.Settings;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Features.Me;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DomainCurrency = dotnet_campus_canteen.Domain.MenuItems.Currency;

namespace dotnet_campus_canteen.Tests.Features.EndToEnd;

/// <summary>
/// Wave-5 end-to-end walk of the whole product flow against the real app on an in-memory
/// SQLite database, using the Fake payment provider (the default under Testing). It stitches
/// together the payment-gated order lifecycle and the runtime admin-settings overlay that the
/// earlier waves added, through the authenticated /api/v2/me student surface and the kitchen
/// queue. Each test asserts HTTP status, response body, and database state throughout.
///
/// Cash path:     POST /api/v2/me/orders (Cash) -> Placed, visible to kitchen, driven to PickedUp.
/// Card path:     POST /api/v2/me/orders (Card) -> AwaitingPayment, hidden from kitchen, then
///                POST /api/v1/payments/orders/{id}/confirm -> Placed and visible.
/// Settings path: PUT /api/v1/admin/settings moves the order cutoff and a later same-day order
///                honors the new value with no restart.
/// </summary>
public class FullProductFlowTests : MeTestBase
{
    // The factory's clock is fixed at 09:00 local, so a same-day lunch window is before the
    // default 10:00 cutoff. A separate kitchen client advanced past 10:00 can record pickup.
    private HttpClient KitchenAfterCutoff(string userId)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow.Date.AddHours(11));
        var client = Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList())
                s.Remove(d);
            s.AddSingleton<TimeProvider>(clock);
        })).CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, KeycloakRealmRoles.KitchenStaff);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);
        return client;
    }

    private async Task<OrderStatus> GetOrderStatusAsync(Guid orderId)
    {
        using var dbScope = CreateDbScope();
        var order = await dbScope.Db.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId);
        return order.Status;
    }

    private async Task<Payment?> FindPaymentAsync(Guid orderId)
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.OrderId == orderId);
    }

    [Fact]
    public async Task Given_CashOrder_When_PlacedThroughMe_Then_PlacedVisibleToKitchenAndDrivenToPickedUp()
    {
        // Arrange: a student with a profile and an orderable menu item with plenty of stock.
        var student = StudentClientFor("e2e-cash-student");
        var kitchen = ClientFor(KeycloakRealmRoles.KitchenStaff, "e2e-cash-cook");
        var kitchenAfterCutoff = KitchenAfterCutoff("e2e-cash-cook");
        await CreateProfileAsync(student, "0744200001");
        var menuItemId = await CreateOrderableMenuItemAsync();

        // Act: place a cash order through the authenticated student surface.
        var createResponse = await student.PostAsJsonAsync("/api/v2/me/orders",
            TomorrowOrder(menuItemId, PaymentMethod.Cash));

        // Assert HTTP + body: a cash order is Placed immediately, with no provider artifacts.
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order.Should().NotBeNull();
        order!.Status.Should().Be(OrderStatus.Placed);
        order.PaymentMethod.Should().Be(PaymentMethod.Cash);
        order.PaymentReference.Should().BeNull();
        order.PaymentClientSecret.Should().BeNull();

        // Assert DB: order Placed, payment CashDue (no provider reference).
        (await GetOrderStatusAsync(order.Id)).Should().Be(OrderStatus.Placed);
        var payment = await FindPaymentAsync(order.Id);
        payment.Should().NotBeNull();
        payment!.Method.Should().Be(PaymentMethod.Cash);
        payment.Status.Should().Be(PaymentStatus.CashDue);

        // Assert: visible to the kitchen queue immediately.
        var queue = await Client.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v1/orders");
        queue.Should().ContainSingle(o => o.Id == order.Id);

        // Act + Assert: the kitchen drives the order to PickedUp.
        (await kitchen.PostAsync($"/api/v2/kitchen/orders/{order.Id}/confirm", null))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await kitchen.PostAsync($"/api/v2/kitchen/orders/{order.Id}/ready", null))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await kitchenAfterCutoff.PostAsync($"/api/v2/kitchen/orders/{order.Id}/picked-up", null))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await GetOrderStatusAsync(order.Id)).Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public async Task Given_CardOrder_When_PlacedThroughMe_Then_AwaitingPaymentHiddenThenConfirmedAndVisible()
    {
        // Arrange
        var student = StudentClientFor("e2e-card-student");
        await CreateProfileAsync(student, "0744200002");
        var menuItemId = await CreateOrderableMenuItemAsync();

        // Act: place a card order.
        var createResponse = await student.PostAsJsonAsync("/api/v2/me/orders",
            TomorrowOrder(menuItemId, PaymentMethod.Card));

        // Assert HTTP + body: a card order starts AwaitingPayment and carries a provider reference.
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.Status.Should().Be(OrderStatus.AwaitingPayment);
        order.PaymentMethod.Should().Be(PaymentMethod.Card);
        order.PaymentReference.Should().NotBeNullOrEmpty();

        // Assert DB: payment Pending with the provider reference echoed back.
        (await GetOrderStatusAsync(order.Id)).Should().Be(OrderStatus.AwaitingPayment);
        var pending = await FindPaymentAsync(order.Id);
        pending!.Method.Should().Be(PaymentMethod.Card);
        pending.Status.Should().Be(PaymentStatus.Pending);
        pending.ProviderReference.Should().Be(order.PaymentReference);

        // Assert: hidden from the kitchen queue while AwaitingPayment.
        var queueBefore = await Client.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v1/orders");
        queueBefore.Should().NotContain(o => o.Id == order.Id);

        // Act: confirm the payment through the payments endpoint.
        var confirmResponse = await Client.PostAsync($"/api/v1/payments/orders/{order.Id}/confirm", content: null);

        // Assert HTTP + body: order Placed, payment Succeeded.
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmBody = await confirmResponse.Content.ReadFromJsonAsync<ConfirmPaymentResponse>();
        confirmBody!.OrderStatus.Should().Be(OrderStatus.Placed);
        confirmBody.PaymentStatus.Should().Be(PaymentStatus.Succeeded);

        // Assert DB + queue: now Placed, Succeeded, and visible to the kitchen.
        (await GetOrderStatusAsync(order.Id)).Should().Be(OrderStatus.Placed);
        (await FindPaymentAsync(order.Id))!.Status.Should().Be(PaymentStatus.Succeeded);

        var queueAfter = await Client.GetFromJsonAsync<List<GetOrdersResponse>>("/api/v1/orders");
        queueAfter.Should().ContainSingle(o => o.Id == order.Id);
    }

    [Fact]
    public async Task Given_CutoffMovedViaAdminSettings_When_SameDayOrderPlaced_Then_NewCutoffIsHonoredWithoutRestart()
    {
        // Arrange: a student and a menu item reachable through the anonymous v1 surface. The clock
        // is fixed at 09:00 local, so a same-day lunch window is initially before the 10:00 cutoff.
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Settings", LastName = "Walk", PhoneNumber = "0744200003" });
        var seededStudent = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Cutoff Item", Price = 5.00m, Currency = DomainCurrency.RON });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        // Act 1: before any override the same-day order is accepted (now 09:00 < cutoff 10:00).
        var beforeOverride = await Client.PostAsJsonAsync("/api/v1/orders",
            SameDayOrder(seededStudent!.Id, item!.Id));
        beforeOverride.StatusCode.Should().Be(HttpStatusCode.Created);

        // Act 2: move the cutoff to 08:00 through the admin settings overlay (SQLite-backed).
        var putResponse = await Client.PutAsJsonAsync("/api/v1/admin/settings",
            new UpdateSettingsRequest(null, new UpdateOrdersDto(8, 0), null, null, null, null));
        putResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act 3 + Assert: a later same-day order is now rejected because the new cutoff has passed,
        // proving the overlay takes effect live on the same running host.
        var afterOverride = await Client.PostAsJsonAsync("/api/v1/orders",
            SameDayOrder(seededStudent.Id, item.Id));
        afterOverride.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await afterOverride.Content.ReadAsStringAsync()).Should().Contain("Orders close");

        // Assert DB: the override row was persisted.
        using var dbScope = CreateDbScope();
        (await dbScope.Db.AppSettings.AnyAsync(r => r.Key == "Orders:OrderCutoffHour" && r.Value == "8"))
            .Should().BeTrue();
    }

    // A pickup window later today (local), so the same-day cutoff check applies.
    private static object SameDayOrder(Guid studentId, Guid menuItemId)
    {
        var today = DateTime.Now.Date.AddHours(12);
        return new
        {
            StudentId = studentId,
            PickupWindow = new { Start = today, End = today.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } },
        };
    }
}

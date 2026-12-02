using System.Collections.Concurrent;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Notifications;

/// <summary>
/// End-to-end delivery (Task 5): a connected student receives one OrderStatusChanged
/// event per kitchen-driven transition, and a different student receives none of them.
/// </summary>
public sealed class OrderStatusNotificationDeliveryTests
{
    // The received notification shape (SignalR deserializes the server record into this).
    private sealed record ReceivedNotification(Guid OrderId, Guid StudentId, OrderStatus Status);

    [Fact]
    public async Task Given_ConnectedStudent_When_KitchenAdvancesOrder_Then_ReceivesOneEventPerTransition()
    {
        // Arrange: a host where pickup is allowed (after the 10:00 cutoff).
        await using var factory = new CanteenWebApplicationFactory(timeOfDay: TimeSpan.FromHours(11));
        await EnsureSchemaAsync(factory);
        var client = factory.CreateClient();

        var orderId = await CreatePlacedOrderAsync(client);
        var studentId = await GetStudentIdForOrderAsync(factory, orderId);

        var received = new ConcurrentQueue<ReceivedNotification>();
        var signal = new SemaphoreSlim(0);

        await using var connection = factory.CreateHubConnection(KeycloakRealmRoles.Student, subject: studentId.ToString());
        connection.On<ReceivedNotification>("OrderStatusChanged", n =>
        {
            received.Enqueue(n);
            signal.Release();
        });
        await connection.StartAsync();

        // Act: confirm -> ready -> picked-up.
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        await WaitForAsync(signal);
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();
        await WaitForAsync(signal);
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null)).EnsureSuccessStatusCode();
        await WaitForAsync(signal);

        // Assert
        var events = received.ToArray();
        events.Should().HaveCount(3);
        events.Select(e => e.Status).Should().ContainInOrder(OrderStatus.Cooking, OrderStatus.Ready, OrderStatus.PickedUp);
        events.Should().OnlyContain(e => e.OrderId == orderId && e.StudentId == studentId);
    }

    [Fact]
    public async Task Given_DifferentStudentConnected_When_OrderAdvances_Then_ReceivesNothing()
    {
        // Arrange
        await using var factory = new CanteenWebApplicationFactory(timeOfDay: TimeSpan.FromHours(11));
        await EnsureSchemaAsync(factory);
        var client = factory.CreateClient();

        var orderId = await CreatePlacedOrderAsync(client);
        var ownerId = await GetStudentIdForOrderAsync(factory, orderId);
        var otherStudentId = Guid.NewGuid();
        otherStudentId.Should().NotBe(ownerId);

        var received = new ConcurrentQueue<ReceivedNotification>();
        await using var connection = factory.CreateHubConnection(KeycloakRealmRoles.Student, subject: otherStudentId.ToString());
        connection.On<ReceivedNotification>("OrderStatusChanged", received.Enqueue);
        await connection.StartAsync();

        // Act: advance the owner's order.
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();

        // Give any (incorrect) delivery a chance to arrive before asserting none did.
        await Task.Delay(500);

        // Assert
        received.Should().BeEmpty();
    }

    private static async Task WaitForAsync(SemaphoreSlim signal)
    {
        var entered = await signal.WaitAsync(TimeSpan.FromSeconds(5));
        entered.Should().BeTrue("a notification should have been delivered within the timeout");
    }

    private static async Task EnsureSchemaAsync(CanteenWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    private static async Task<Guid> GetStudentIdForOrderAsync(CanteenWebApplicationFactory factory, Guid orderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        var order = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId);
        return order.StudentId;
    }

    private static async Task<Guid> CreatePlacedOrderAsync(HttpClient client)
    {
        var studentRes = await client.PostAsJsonAsync("/api/v1/student", new { FirstName = "Ana", LastName = "Pop", PhoneNumber = "0711000000" });
        var student = await studentRes.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemRes = await client.PostAsJsonAsync("/api/v1/kitchen/menuitem", new
        {
            Name = "Burger",
            Price = 12.00m,
            Currency = Currency.USD,
            Ingredients = new[] { Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese }
        });
        var item = await itemRes.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        await client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Bun}", new { Quantity = 100 });
        await client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.BeefPatty}", new { Quantity = 100 });
        await client.PutAsJsonAsync($"/api/v1/kitchen/stocks/{Ingredient.Cheese}", new { Quantity = 100 });

        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(12);
        var orderRes = await client.PostAsJsonAsync("/api/v1/student/orders", new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = start, End = start.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 2 } }
        });
        var order = await orderRes.Content.ReadFromJsonAsync<CreateOrderResponse>();
        order!.Status.Should().Be(OrderStatus.Placed);
        return order.Id;
    }
}

using System.Net.Http.Json;
using System.Text.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Notifications;

/// <summary>
/// Wave 2 write-path contract: each kitchen-driven transition no longer pushes over SignalR
/// inline. Instead it durably enqueues one OrderStatusChanged outbox row (in the same
/// transaction as the state change), carrying the owning student's id. Actual SignalR
/// delivery of those rows is the job of the Wave 4 background dispatcher; this test pins the
/// write path those later waves read from. Previously this asserted inline SignalR receipt;
/// that behavior was retired when the handlers stopped calling the notifier.
/// </summary>
public sealed class OrderStatusNotificationDeliveryTests
{
    private static readonly JsonSerializerOptions PayloadOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Given_PlacedOrder_When_KitchenAdvancesOrder_Then_OneOutboxRowPerTransition()
    {
        // Arrange: a host where pickup is allowed (after the 10:00 cutoff).
        await using var factory = new CanteenWebApplicationFactory(timeOfDay: TimeSpan.FromHours(11));
        await EnsureSchemaAsync(factory);
        var client = factory.CreateClient();

        var orderId = await CreatePlacedOrderAsync(client);
        var studentId = await GetStudentIdForOrderAsync(factory, orderId);

        // Act: confirm -> ready -> picked-up.
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/picked-up", null)).EnsureSuccessStatusCode();

        // Assert: one unprocessed outbox row per transition, each addressed to the owner.
        var events = await LoadOutboxEventsForOrderAsync(factory, orderId);
        events.Should().HaveCount(3);
        events.Select(e => e.Status).Should().ContainInOrder(OrderStatus.Cooking, OrderStatus.Ready, OrderStatus.PickedUp);
        events.Should().OnlyContain(e => e.OrderId == orderId && e.StudentId == studentId);
    }

    [Fact]
    public async Task Given_OrderAdvances_Then_OutboxRowsCarryOnlyTheOwningStudent()
    {
        // Arrange
        await using var factory = new CanteenWebApplicationFactory(timeOfDay: TimeSpan.FromHours(11));
        await EnsureSchemaAsync(factory);
        var client = factory.CreateClient();

        var orderId = await CreatePlacedOrderAsync(client);
        var ownerId = await GetStudentIdForOrderAsync(factory, orderId);
        var otherStudentId = Guid.NewGuid();
        otherStudentId.Should().NotBe(ownerId);

        // Act: advance the owner's order.
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/confirm", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/kitchen/orders/{orderId}/ready", null)).EnsureSuccessStatusCode();

        // Assert: every row is addressed to the owner, none to any other student.
        var events = await LoadOutboxEventsForOrderAsync(factory, orderId);
        events.Should().NotBeEmpty();
        events.Should().OnlyContain(e => e.StudentId == ownerId);
        events.Should().NotContain(e => e.StudentId == otherStudentId);
    }

    private static async Task<IReadOnlyList<OrderStatusChanged>> LoadOutboxEventsForOrderAsync(
        CanteenWebApplicationFactory factory, Guid orderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
        var rows = await db.OutboxMessages.AsNoTracking().ToListAsync();
        return rows
            .Where(m => m.Type == "OrderStatusChanged" && m.ProcessedAt == null)
            .Select(m => JsonSerializer.Deserialize<OrderStatusChanged>(m.Payload, PayloadOptions)!)
            .Where(e => e.OrderId == orderId)
            .ToList();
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

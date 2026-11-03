using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

/// <summary>Shared Arrange helpers for the order lifecycle (confirm / ready / picked-up / no-show / almost-ready) slices.</summary>
public abstract class OrderLifecycleTestBase : IntegrationTestBase
{
    protected static readonly Guid UnknownOrderId = Guid.Parse("00000000-0000-0000-0000-0000000000ff");

    protected async Task<Guid> CreatePlacedOrderAsync(HttpClient? client = null)
    {
        client ??= Client;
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

    protected async Task<Guid> CreateConfirmedOrderAsync(HttpClient? client = null)
    {
        client ??= Client;
        var id = await CreatePlacedOrderAsync(client);
        var res = await client.PostAsync($"/api/v1/kitchen/orders/{id}/confirm", null);
        res.EnsureSuccessStatusCode();
        return id;
    }

    protected async Task<Order?> FindOrderAsync(Guid id)
    {
        using var dbScope = CreateDbScope();
        return await dbScope.Db.Orders.FindAsync(id);
    }
}

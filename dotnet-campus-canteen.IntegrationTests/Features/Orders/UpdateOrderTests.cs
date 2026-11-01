// Features/Orders/UpdateOrderTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.UpdateOrder;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class UpdateOrderTests : IntegrationTestBase
{
    private async Task<CreateOrderResponse> SeedOrderAsync()
    {
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Order", LastName = "User", PhoneNumber = "0700000000" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Burger", Price = 8.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var pickupStart = DateTime.UtcNow.AddHours(2);
        var orderRequest = new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        };

        var orderResponse = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        return (await orderResponse.Content.ReadFromJsonAsync<CreateOrderResponse>())!;
    }

    [Fact]
    public async Task Given_PlacedOrder_When_UpdateOrderToCancelled_Then_Returns200AndPersistsStatus()
    {
        // Arrange
        var order = await SeedOrderAsync();
        var updateRequest = new { Status = OrderStatus.Cancelled };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateOrderResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(order.Id);
        body.Status.Should().Be(OrderStatus.Cancelled);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Orders.FindAsync(order.Id);
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Given_NonExistentOrder_When_UpdateOrder_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var updateRequest = new { Status = OrderStatus.Cancelled };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/orders/{nonExistentId}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CancelledOrder_When_UpdateOrderToPickedUp_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var order = await SeedOrderAsync();
        await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", new { Status = OrderStatus.Cancelled });

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", new { Status = OrderStatus.PickedUp });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Orders.FindAsync(order.Id);
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task Given_PlacedOrder_When_UpdateOrderToCooking_Then_Returns200AndPersistsStatus()
    {
        // Arrange
        var order = await SeedOrderAsync();
        var updateRequest = new { Status = OrderStatus.Cooking };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateOrderResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(order.Id);
        body.Status.Should().Be(OrderStatus.Cooking);

        using var dbScope = CreateDbScope();
        var saved = await dbScope.Db.Orders.FindAsync(order.Id);
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_CookingOrder_When_UpdateOrderToCancelled_Then_Returns400AndStatusRemainsCooking()
    {
        // Arrange
        var order = await SeedOrderAsync();
        await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", new { Status = OrderStatus.Cooking });

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/orders/{order.Id}", new { Status = OrderStatus.Cancelled });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadAsStringAsync();
        error.Should().Contain("Cooking");

        using var dbScope = CreateDbScope();
        var saved = await dbScope.Db.Orders.FindAsync(order.Id);
        saved.Should().NotBeNull();
        saved!.Status.Should().Be(OrderStatus.Cooking);
    }
}

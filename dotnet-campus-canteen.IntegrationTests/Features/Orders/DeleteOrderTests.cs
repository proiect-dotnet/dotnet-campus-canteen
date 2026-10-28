// Features/Orders/DeleteOrderTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class DeleteOrderTests : IntegrationTestBase
{
    private async Task<CreateOrderResponse> SeedOrderAsync()
    {
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Del", LastName = "User", PhoneNumber = "0711111111" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Fries", Price = 3.00m, Currency = Currency.EUR });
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
    public async Task Given_ExistingOrder_When_DeleteOrder_Then_Returns204AndRemovedFromDatabase()
    {
        // Arrange
        var order = await SeedOrderAsync();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/orders/{order.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Orders.FindAsync(order.Id);
        saved.Should().BeNull();
    }

    [Fact]
    public async Task Given_NonExistentOrder_When_DeleteOrder_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/orders/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }
}

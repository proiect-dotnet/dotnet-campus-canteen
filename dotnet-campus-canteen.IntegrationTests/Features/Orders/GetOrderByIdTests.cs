// Features/Orders/GetOrderByIdTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class GetOrderByIdTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingOrder_When_GetOrderById_Then_Returns200WithOrder()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Test", LastName = "Student", PhoneNumber = "0700000001" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Item", Price = 5.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var pickupStart = DateTime.UtcNow.AddHours(1);
        var orderRequest = new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        };

        var createResponse = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        var created = await createResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();

        // Act
        var response = await Client.GetAsync($"/api/v1/orders/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetOrderByIdResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.StudentId.Should().Be(student.Id);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Orders.FindAsync(created.Id);
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_NonExistentId_When_GetOrderById_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"/api/v1/orders/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }
}

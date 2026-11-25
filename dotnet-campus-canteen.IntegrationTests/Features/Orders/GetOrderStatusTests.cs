using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderStatus;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class GetOrderStatusTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingOrder_When_GetOrderStatus_Then_Returns200WithOrderStatus()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Student", LastName = "StatusTest", PhoneNumber = "0700000088" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Soup", Price = 4.00m, Currency = Currency.EUR });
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
        var response = await Client.GetAsync($"/api/v1/orders/{created!.Id}/status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetOrderStatusResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.Status.Should().Be(OrderStatus.Placed);
        body.PickupWindow.Start.Should().BeCloseTo(pickupStart, precision: TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Given_NonExistentId_When_GetOrderStatus_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"/api/v1/orders/{nonExistentId}/status");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}

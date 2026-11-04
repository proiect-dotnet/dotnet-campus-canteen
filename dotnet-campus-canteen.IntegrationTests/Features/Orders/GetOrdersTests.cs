// Features/Orders/GetOrdersTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.GetOrders;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class GetOrdersTests : IntegrationTestBase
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

    [Fact]
    public async Task Given_NoOrders_When_GetOrders_Then_Returns200WithEmptyList()
    {
        // Arrange
        // (no orders seeded)

        // Act
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        body.Should().NotBeNull();
        body.Should().BeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingOrders_When_GetOrders_Then_Returns200WithAllOrders()
    {
        // Arrange
        var (studentId, menuItemId) = await SeedStudentAndMenuItemAsync();
        var pickupStart = DateTime.UtcNow.AddHours(1);

        var orderRequest = new
        {
            StudentId = studentId,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = menuItemId, Quantity = 1 } }
        };

        await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);

        // Act
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetOrdersResponse>>();
        body.Should().NotBeNull();
        body!.Count.Should().Be(1);
        body[0].StudentId.Should().Be(studentId);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Orders.Count().Should().Be(1);
    }
}

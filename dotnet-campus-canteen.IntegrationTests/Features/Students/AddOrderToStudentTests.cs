// Features/Students/AddOrderToStudentTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.AddOrderToStudent;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class AddOrderToStudentTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_AddOrderToStudent_Then_Returns200AndPersistsOrderId()
    {
        // Arrange
        var (studentId, orderId) = await SeedStudentAndOrderAsync();
        var request = new { OrderId = orderId };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/student/{studentId}/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<AddOrderToStudentResponse>();
        body.Should().NotBeNull();
        body!.StudentId.Should().Be(studentId);
        body.OrderId.Should().Be(orderId);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(studentId);
        saved.Should().NotBeNull();
        saved!.OrderHistory.Should().Contain(orderId);
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_AddOrderToStudent_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { OrderId = Guid.NewGuid() };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/student/{nonExistentId}/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DuplicateOrderId_When_AddOrderToStudent_Then_Returns409AndDatabaseUnchanged()
    {
        // Arrange
        var (studentId, orderId) = await SeedStudentAndOrderAsync();
        var request = new { OrderId = orderId };
        await Client.PostAsJsonAsync($"/api/v1/student/{studentId}/orders", request);

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/student/{studentId}/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(studentId);
        saved.Should().NotBeNull();
        saved!.OrderHistory.Count.Should().Be(1);
    }

    private async Task<(Guid StudentId, Guid OrderId)> SeedStudentAndOrderAsync()
    {
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Bob", LastName = "Dylan", PhoneNumber = "0712341234" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var itemResponse = await Client.PostAsJsonAsync("/api/v1/menuitem",
            new { Name = "Test Item", Price = 5.00m, Currency = Currency.EUR });
        var item = await itemResponse.Content.ReadFromJsonAsync<CreateMenuItemResponse>();

        var pickupStart = DateTime.UtcNow.AddHours(1);
        var orderResponse = await Client.PostAsJsonAsync("/api/v1/orders", new
        {
            StudentId = student!.Id,
            PickupWindow = new { Start = pickupStart, End = pickupStart.AddMinutes(15) },
            Lines = new[] { new { MenuItemId = item!.Id, Quantity = 1 } }
        });
        var order = await orderResponse.Content.ReadFromJsonAsync<CreateOrderResponse>();

        return (student.Id, order!.Id);
    }
}

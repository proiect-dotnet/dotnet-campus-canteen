// Features/Students/RemoveOrderFromStudentTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class RemoveOrderFromStudentTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingOrderInStudentHistory_When_RemoveOrderFromStudent_Then_Returns204AndRemovedFromDatabase()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Paul", LastName = "McCartney", PhoneNumber = "0733333333" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var orderId = Guid.NewGuid();
        await Client.PostAsJsonAsync($"/api/v1/student/{student!.Id}/orders", new { OrderId = orderId });

        // Act
        var response = await Client.DeleteAsync($"/api/v1/student/{student.Id}/orders/{orderId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(student.Id);
        saved.Should().NotBeNull();
        saved!.OrderHistory.Should().NotContain(orderId);
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_RemoveOrderFromStudent_Then_Returns404()
    {
        // Arrange
        var nonExistentStudentId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/student/{nonExistentStudentId}/orders/{orderId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OrderNotInStudentHistory_When_RemoveOrderFromStudent_Then_Returns404AndDatabaseUnchanged()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Paul", LastName = "McCartney", PhoneNumber = "0733333333" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var nonExistentOrderId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/student/{student!.Id}/orders/{nonExistentOrderId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(student.Id);
        saved.Should().NotBeNull();
        saved!.OrderHistory.Should().BeEmpty();
    }
}

// Features/Students/AddOrderToStudentTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.AddOrderToStudent;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class AddOrderToStudentTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_AddOrderToStudent_Then_Returns200AndPersistsOrderId()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Bob", LastName = "Dylan", PhoneNumber = "0712341234" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var orderId = Guid.NewGuid();
        var request = new { OrderId = orderId };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/student/{student!.Id}/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<AddOrderToStudentResponse>();
        body.Should().NotBeNull();
        body!.StudentId.Should().Be(student.Id);
        body.OrderId.Should().Be(orderId);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(student.Id);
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
    public async Task Given_DuplicateOrderId_When_AddOrderToStudent_Then_Returns400AndDatabaseUnchanged()
    {
        // Arrange
        var studentResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Bob", LastName = "Dylan", PhoneNumber = "0712341234" });
        var student = await studentResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var orderId = Guid.NewGuid();
        var request = new { OrderId = orderId };
        await Client.PostAsJsonAsync($"/api/v1/student/{student!.Id}/orders", request);

        // Act
        var response = await Client.PostAsJsonAsync($"/api/v1/student/{student.Id}/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(student.Id);
        saved.Should().NotBeNull();
        saved!.OrderHistory.Count.Should().Be(1);
    }
}

// Features/Students/DeleteStudentTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class DeleteStudentTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_DeleteStudent_Then_Returns204AndRemovedFromDatabase()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Eve", LastName = "Brown", PhoneNumber = "0766666666" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/student/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().BeNull();
    }

    [Fact]
    public async Task Given_NonExistentId_When_DeleteStudent_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.DeleteAsync($"/api/v1/student/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }
}

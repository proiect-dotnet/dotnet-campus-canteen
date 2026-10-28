// Features/Students/UpdateStudentTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudent;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class UpdateStudentTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_UpdateStudent_Then_Returns200AndPersistsUpdate()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Old", LastName = "Name", PhoneNumber = "0700000001" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var updateRequest = new { FirstName = "New", LastName = "Surname", PhoneNumber = "0788888888" };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/student/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateStudentResponse>();
        body.Should().NotBeNull();
        body!.FirstName.Should().Be("New");
        body.LastName.Should().Be("Surname");
        body.PhoneNumber.Should().Be("0788888888");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.FirstName.Should().Be("New");
        saved.LastName.Should().Be("Surname");
    }

    [Fact]
    public async Task Given_NonExistentId_When_UpdateStudent_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var updateRequest = new { FirstName = "Alice", LastName = "Smith", PhoneNumber = "0700000001" };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/student/{nonExistentId}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_BlankFirstName_When_UpdateStudent_Then_Returns400AndDatabaseUnchanged(
        string blankFirstName)
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Alice", LastName = "Smith", PhoneNumber = "0700000001" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var updateRequest = new { FirstName = blankFirstName, LastName = "Smith", PhoneNumber = "0700000001" };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/student/{created!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.FirstName.Should().Be("Alice");
    }
}

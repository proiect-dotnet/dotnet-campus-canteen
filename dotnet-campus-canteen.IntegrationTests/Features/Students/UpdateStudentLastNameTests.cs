// Features/Students/UpdateStudentLastNameTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudentLastName;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class UpdateStudentLastNameTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_UpdateStudentLastName_Then_Returns200AndPersistsLastName()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "John", LastName = "OldLast", PhoneNumber = "0788888888" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var request = new { LastName = "NewLast" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{created!.Id}/lastname", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateStudentLastNameResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.LastName.Should().Be("NewLast");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.LastName.Should().Be("NewLast");
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_UpdateStudentLastName_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { LastName = "NewLast" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{nonExistentId}/lastname", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankLastName_When_UpdateStudentLastName_Then_Returns400AndDatabaseUnchanged(
        string? lastName)
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "John", LastName = "OriginalLast", PhoneNumber = "0788888888" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var request = new { LastName = lastName };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{created!.Id}/lastname", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.LastName.Should().Be("OriginalLast");
    }
}

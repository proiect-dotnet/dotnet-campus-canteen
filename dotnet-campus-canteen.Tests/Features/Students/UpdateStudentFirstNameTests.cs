// Features/Students/UpdateStudentFirstNameTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class UpdateStudentFirstNameTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_UpdateStudentFirstName_Then_Returns200AndPersistsFirstName()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "OldFirst", LastName = "Smith", PhoneNumber = "0777777777" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var request = new { FirstName = "NewFirst" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{created!.Id}/firstname", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateStudentFirstNameResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.FirstName.Should().Be("NewFirst");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.FirstName.Should().Be("NewFirst");
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_UpdateStudentFirstName_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { FirstName = "NewFirst" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{nonExistentId}/firstname", request);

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
    public async Task Given_BlankFirstName_When_UpdateStudentFirstName_Then_Returns400AndDatabaseUnchanged(
        string? firstName)
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "OriginalFirst", LastName = "Smith", PhoneNumber = "0777777777" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var request = new { FirstName = firstName };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{created!.Id}/firstname", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.FirstName.Should().Be("OriginalFirst");
    }
}

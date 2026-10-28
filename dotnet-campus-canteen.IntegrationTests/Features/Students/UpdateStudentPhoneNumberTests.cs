// Features/Students/UpdateStudentPhoneNumberTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class UpdateStudentPhoneNumberTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_UpdateStudentPhoneNumber_Then_Returns200AndPersistsPhoneNumber()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "John", LastName = "Doe", PhoneNumber = "0700000000" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var request = new { PhoneNumber = "0799999999" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{created!.Id}/phonenumber", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateStudentPhoneNumberResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.PhoneNumber.Should().Be("0799999999");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.PhoneNumber.Should().Be("0799999999");
    }

    [Fact]
    public async Task Given_NonExistentStudent_When_UpdateStudentPhoneNumber_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new { PhoneNumber = "0799999999" };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{nonExistentId}/phonenumber", request);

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
    public async Task Given_BlankPhoneNumber_When_UpdateStudentPhoneNumber_Then_Returns400AndDatabaseUnchanged(
        string? phoneNumber)
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "John", LastName = "Doe", PhoneNumber = "0700000000" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        var request = new { PhoneNumber = phoneNumber };

        // Act
        var response = await Client.PatchAsJsonAsync($"/api/v1/student/{created!.Id}/phonenumber", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
        saved!.PhoneNumber.Should().Be("0700000000");
    }
}

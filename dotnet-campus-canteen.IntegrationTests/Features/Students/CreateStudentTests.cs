// Features/Students/CreateStudentTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class CreateStudentTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ValidRequest_When_CreateStudent_Then_Returns201AndPersistsStudent()
    {
        // Arrange
        var request = new { FirstName = "Alice", LastName = "Smith", PhoneNumber = "0712345678" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/student", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateStudentResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().NotBeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(body.Id);
        saved.Should().NotBeNull();
        saved!.FirstName.Should().Be("Alice");
        saved.LastName.Should().Be("Smith");
        saved.PhoneNumber.Should().Be("0712345678");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankFirstName_When_CreateStudent_Then_Returns400AndDatabaseUnchanged(
        string? firstName)
    {
        // Arrange
        var request = new { FirstName = firstName, LastName = "Smith", PhoneNumber = "0712345678" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/student", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankLastName_When_CreateStudent_Then_Returns400AndDatabaseUnchanged(
        string? lastName)
    {
        // Arrange
        var request = new { FirstName = "Alice", LastName = lastName, PhoneNumber = "0712345678" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/student", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Given_BlankPhoneNumber_When_CreateStudent_Then_Returns400AndDatabaseUnchanged(
        string? phone)
    {
        // Arrange
        var request = new { FirstName = "Alice", LastName = "Smith", PhoneNumber = phone };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/student", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }
}

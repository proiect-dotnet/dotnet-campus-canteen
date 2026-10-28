// Features/Students/GetStudentsTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.GetStudents;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class GetStudentsTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_NoStudents_When_GetStudents_Then_Returns200WithEmptyList()
    {
        // Arrange
        // (no students seeded)

        // Act
        var response = await Client.GetAsync("/api/v1/student");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetStudentsResponse>>();
        body.Should().NotBeNull();
        body.Should().BeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ExistingStudents_When_GetStudents_Then_Returns200WithAllStudents()
    {
        // Arrange
        await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Alice", LastName = "Smith", PhoneNumber = "0700000001" });
        await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Bob", LastName = "Jones", PhoneNumber = "0700000002" });

        // Act
        var response = await Client.GetAsync("/api/v1/student");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetStudentsResponse>>();
        body.Should().NotBeNull();
        body!.Count.Should().Be(2);
        body.Select(s => s.FirstName).Should().Contain("Alice").And.Contain("Bob");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Count().Should().Be(2);
    }
}

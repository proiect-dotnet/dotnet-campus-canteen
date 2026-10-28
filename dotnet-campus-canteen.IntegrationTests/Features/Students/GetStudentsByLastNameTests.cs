// Features/Students/GetStudentsByLastNameTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.GetStudentsByLastName;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class GetStudentsByLastNameTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_MatchingStudents_When_GetStudentsByLastName_Then_Returns200WithMatchingStudents()
    {
        // Arrange
        await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "John", LastName = "Lennon", PhoneNumber = "0755555551" });
        await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Julian", LastName = "Lennon", PhoneNumber = "0755555552" });
        await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Ringo", LastName = "Starr", PhoneNumber = "0755555553" });

        // Act
        var response = await Client.GetAsync("/api/v1/student/lastname/Lennon");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetStudentsByLastNameResponse>>();
        body.Should().NotBeNull();
        body!.Count.Should().Be(2);
        body.Select(s => s.FirstName).Should().Contain("John").And.Contain("Julian");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Count().Should().Be(3);
    }

    [Fact]
    public async Task Given_NoMatchingStudents_When_GetStudentsByLastName_Then_Returns200WithEmptyList()
    {
        // Arrange
        await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Ringo", LastName = "Starr", PhoneNumber = "0755555553" });

        // Act
        var response = await Client.GetAsync("/api/v1/student/lastname/NonExistent");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<List<GetStudentsByLastNameResponse>>();
        body.Should().NotBeNull();
        body.Should().BeEmpty();

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Count().Should().Be(1);
    }
}

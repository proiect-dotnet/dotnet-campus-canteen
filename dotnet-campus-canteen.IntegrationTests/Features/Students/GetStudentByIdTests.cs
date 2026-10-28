// Features/Students/GetStudentByIdTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.GetStudentById;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class GetStudentByIdTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_GetStudentById_Then_Returns200WithStudent()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "Carol", LastName = "White", PhoneNumber = "0799999999" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        // Act
        var response = await Client.GetAsync($"/api/v1/student/{created!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetStudentByIdResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created.Id);
        body.FirstName.Should().Be("Carol");
        body.LastName.Should().Be("White");
        body.PhoneNumber.Should().Be("0799999999");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_NonExistentId_When_GetStudentById_Then_Returns404()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"/api/v1/student/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }
}

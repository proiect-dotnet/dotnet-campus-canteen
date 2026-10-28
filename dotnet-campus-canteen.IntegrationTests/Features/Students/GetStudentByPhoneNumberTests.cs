// Features/Students/GetStudentByPhoneNumberTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using dotnet_campus_canteen.Tests.Infrastructure;
using dotnet_campus_canteen.Features.Students.CreateStudent;
using dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;

namespace dotnet_campus_canteen.Tests.Features.Students;

public class GetStudentByPhoneNumberTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ExistingStudent_When_GetStudentByPhoneNumber_Then_Returns200WithStudent()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync("/api/v1/student",
            new { FirstName = "George", LastName = "Harrison", PhoneNumber = "0744444444" });
        var created = await createResponse.Content.ReadFromJsonAsync<CreateStudentResponse>();

        // Act
        var response = await Client.GetAsync("/api/v1/student/phonenumber/0744444444");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetStudentByPhoneNumberResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(created!.Id);
        body.PhoneNumber.Should().Be("0744444444");
        body.FirstName.Should().Be("George");

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        var saved = await db.Students.FindAsync(created.Id);
        saved.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_NonExistentPhoneNumber_When_GetStudentByPhoneNumber_Then_Returns404()
    {
        // Arrange
        // (no students)

        // Act
        var response = await Client.GetAsync("/api/v1/student/phonenumber/0700000000");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dbScope = CreateDbScope();
        var db = dbScope.Db;
        db.Students.Should().BeEmpty();
    }
}

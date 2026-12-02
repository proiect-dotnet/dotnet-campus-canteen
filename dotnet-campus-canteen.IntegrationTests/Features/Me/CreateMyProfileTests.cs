using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Features.Me.CreateMyProfile;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

public class CreateMyProfileTests : MeTestBase
{
    [Fact]
    public async Task Given_StudentWithoutProfile_When_CreateMyProfile_Then_Returns201AndLinksAccountToNewStudent()
    {
        // Arrange
        var client = StudentClientFor("new-user");

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/me/profile",
            new { PhoneNumber = "0733000001", Allergies = new[] { Allergen.Dairy } });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateMyProfileResponse>();
        body!.StudentId.Should().NotBeEmpty();

        (await FindAccountAsync("new-user"))!.StudentId.Should().Be(body.StudentId);
        using var dbScope = CreateDbScope();
        var student = await dbScope.Db.Students.FindAsync(body.StudentId);
        student!.FirstName.Should().Be("Test");
        student.LastName.Should().Be("new-user");
        student.Allergies.Should().Equal(Allergen.Dairy);
    }

    [Fact]
    public async Task Given_ProfileAlreadyExists_When_CreateMyProfile_Then_Returns409AndKeepsOneStudent()
    {
        // Arrange
        var client = StudentClientFor("twice-user");
        var firstId = await CreateProfileAsync(client, "0733000002");

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0733000003" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await FindAccountAsync("twice-user"))!.StudentId.Should().Be(firstId);
        using var dbScope = CreateDbScope();
        dbScope.Db.Students.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_KitchenStaff_When_CreateMyProfile_Then_Returns403AndCreatesNothing()
    {
        // Arrange
        var client = ClientFor(KeycloakRealmRoles.KitchenStaff, "cook-profile");

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0733000004" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await FindAccountAsync("cook-profile")).Should().BeNull();
        using var dbScope = CreateDbScope();
        dbScope.Db.Students.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_BlankPhoneNumber_When_CreateMyProfile_Then_Returns400AndCreatesNothing()
    {
        // Arrange
        var client = StudentClientFor("blank-phone-user");

        // Act
        var response = await client.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "  " });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await FindAccountAsync("blank-phone-user")).Should().BeNull();
        using var dbScope = CreateDbScope();
        dbScope.Db.Students.Should().BeEmpty();
    }
}

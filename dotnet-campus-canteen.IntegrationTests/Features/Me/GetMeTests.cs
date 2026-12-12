using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Features.Me.GetMe;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

public class GetMeTests : MeTestBase
{
    [Fact]
    public async Task Given_NoToken_When_GetMe_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync("/api/v2/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await FindAccountAsync("anonymous")).Should().BeNull();
    }

    [Fact]
    public async Task Given_StudentWithoutProfile_When_GetMe_Then_Returns200WithRoleAndNoStudent()
    {
        // Arrange
        var client = StudentClientFor("user-no-profile");

        // Act
        var response = await client.GetAsync("/api/v2/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMeResponse>();
        body!.UserId.Should().Be("user-no-profile");
        body.Roles.Should().Contain(KeycloakRealmRoles.Student);
        body.Student.Should().BeNull();

        (await FindAccountAsync("user-no-profile")).Should().BeNull();
    }

    [Fact]
    public async Task Given_StudentWithProfile_When_GetMe_Then_Returns200WithLinkedStudent()
    {
        // Arrange
        var client = StudentClientFor("user-with-profile");
        var studentId = await CreateProfileAsync(client, "0722000001");

        // Act
        var response = await client.GetAsync("/api/v2/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMeResponse>();
        body!.Student.Should().NotBeNull();
        body.Student!.Id.Should().Be(studentId);
        body.Student.PhoneNumber.Should().Be("0722000001");

        (await FindAccountAsync("user-with-profile"))!.StudentId.Should().Be(studentId);
    }

    [Fact]
    public async Task Given_KitchenStaff_When_GetMe_Then_Returns200WithKitchenRole()
    {
        // Arrange
        var client = ClientFor(KeycloakRealmRoles.KitchenStaff, "cook-1");

        // Act
        var response = await client.GetAsync("/api/v2/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMeResponse>();
        body!.Roles.Should().Equal(KeycloakRealmRoles.KitchenStaff);
        body.Student.Should().BeNull();

        (await FindAccountAsync("cook-1")).Should().BeNull();
    }
}

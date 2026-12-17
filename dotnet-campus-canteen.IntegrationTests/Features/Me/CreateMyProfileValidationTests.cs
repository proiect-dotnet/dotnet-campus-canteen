using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Me;

/// <summary>
/// End-to-end: input-shape validation on POST /api/v2/me/profile. A malformed phone number
/// is rejected with 400 by the validator before the handler; a valid one is accepted.
/// </summary>
public class CreateMyProfileValidationTests : MeTestBase
{
    [Fact]
    public async Task Given_MalformedPhone_When_CreatingProfile_Then_Returns400()
    {
        var student = StudentClientFor("profile-bad-phone");

        var res = await student.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "not-a-phone" });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await res.Content.ReadAsStringAsync();
        body.Should().Contain("Phone number");
    }

    [Fact]
    public async Task Given_BlankPhone_When_CreatingProfile_Then_Returns400()
    {
        var student = StudentClientFor("profile-blank-phone");

        var res = await student.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "" });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_ValidPhone_When_CreatingProfile_Then_Succeeds()
    {
        var student = StudentClientFor("profile-ok-phone");

        var res = await student.PostAsJsonAsync("/api/v2/me/profile", new { PhoneNumber = "0744555666" });

        res.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}

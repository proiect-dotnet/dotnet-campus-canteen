using System.Security.Claims;
using System.Text.Json;
using dotnet_campus_canteen.Infrastructure.Authentication;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Infrastructure.Authentication;

public sealed class KeycloakRolesClaimsTransformationTests
{
    private const string AuthenticationType = "TestKeycloak";

    private static readonly KeycloakRolesClaimsTransformation Transformation = new();

    private static readonly IAuthorizationService AuthorizationService = BuildAuthorizationService();

    private static ClaimsPrincipal PrincipalWithRealmAccess(params string[] roles)
    {
        var realmAccess = JsonSerializer.Serialize(new { roles });
        var identity = new ClaimsIdentity(
            [new Claim(KeycloakRolesClaimsTransformation.RealmAccessClaimType, realmAccess)],
            AuthenticationType);
        return new ClaimsPrincipal(identity);
    }

    private static IAuthorizationService BuildAuthorizationService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(AuthenticationExtensions.ConfigureAuthorizationPolicies);
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static async Task<ClaimsPrincipal> Transform(ClaimsPrincipal principal) =>
        await Transformation.TransformAsync(principal);

    [Fact]
    public async Task Given_RealmAccessWithKitchenStaff_When_Transforming_Then_AddsKitchenStaffRoleClaim()
    {
        // Arrange
        var principal = PrincipalWithRealmAccess(KeycloakRealmRoles.KitchenStaff);

        // Act
        var transformed = await Transform(principal);

        // Assert
        transformed.Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
            .Should().ContainSingle().Which.Should().Be(KeycloakRealmRoles.KitchenStaff);
        transformed.IsInRole(KeycloakRealmRoles.KitchenStaff).Should().BeTrue();
    }

    [Fact]
    public async Task Given_KitchenStaffPrincipal_When_EvaluatingPolicies_Then_SatisfiesKitchenStaffButNotStudentOnly()
    {
        // Arrange
        var principal = await Transform(PrincipalWithRealmAccess(KeycloakRealmRoles.KitchenStaff));

        // Act
        var kitchen = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.KitchenStaff);
        var student = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.StudentOnly);
        var authenticated = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.Authenticated);

        // Assert
        kitchen.Succeeded.Should().BeTrue();
        student.Succeeded.Should().BeFalse();
        authenticated.Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Given_StudentPrincipal_When_EvaluatingPolicies_Then_SatisfiesStudentOnlyButNotKitchenStaff()
    {
        // Arrange
        var principal = await Transform(PrincipalWithRealmAccess(KeycloakRealmRoles.Student));

        // Act
        var student = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.StudentOnly);
        var kitchen = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.KitchenStaff);
        var authenticated = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.Authenticated);

        // Assert
        student.Succeeded.Should().BeTrue();
        kitchen.Succeeded.Should().BeFalse();
        authenticated.Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Given_PrincipalWithNoRoles_When_EvaluatingRolePolicies_Then_SatisfiesNeither()
    {
        // Arrange
        var principal = await Transform(PrincipalWithRealmAccess());

        // Act
        var student = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.StudentOnly);
        var kitchen = await AuthorizationService.AuthorizeAsync(principal, AuthorizationPolicies.KitchenStaff);

        // Assert
        principal.Claims.Should().NotContain(c => c.Type == ClaimTypes.Role);
        student.Succeeded.Should().BeFalse();
        kitchen.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task Given_PrincipalWithoutRealmAccessClaim_When_Transforming_Then_AddsNoRoleClaims()
    {
        // Arrange
        var identity = new ClaimsIdentity([], AuthenticationType);
        var principal = new ClaimsPrincipal(identity);

        // Act
        var transformed = await Transform(principal);

        // Assert
        transformed.Claims.Should().NotContain(c => c.Type == ClaimTypes.Role);
    }

    [Fact]
    public async Task Given_TransformationAppliedTwice_When_Transforming_Then_DoesNotAddDuplicateRoleClaims()
    {
        // Arrange
        var principal = PrincipalWithRealmAccess(KeycloakRealmRoles.KitchenStaff, KeycloakRealmRoles.Student);

        // Act
        await Transform(principal);
        var transformed = await Transform(principal);

        // Assert
        transformed.Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
            .Should().BeEquivalentTo([KeycloakRealmRoles.KitchenStaff, KeycloakRealmRoles.Student]);
    }

    [Fact]
    public async Task Given_MalformedRealmAccessJson_When_Transforming_Then_AddsNoRoleClaims()
    {
        // Arrange
        var identity = new ClaimsIdentity(
            [new Claim(KeycloakRolesClaimsTransformation.RealmAccessClaimType, "{ not valid json")],
            AuthenticationType);
        var principal = new ClaimsPrincipal(identity);

        // Act
        var transformed = await Transform(principal);

        // Assert
        transformed.Claims.Should().NotContain(c => c.Type == ClaimTypes.Role);
    }
}

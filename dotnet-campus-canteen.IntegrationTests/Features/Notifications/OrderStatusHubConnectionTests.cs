using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR.Client;

namespace dotnet_campus_canteen.Tests.Features.Notifications;

/// <summary>
/// Connection-level authorization for the order status hub (Task 4): the hub requires
/// an authenticated user, so an anonymous connection is refused while an authenticated
/// student connects successfully.
/// </summary>
public sealed class OrderStatusHubConnectionTests
{
    [Fact]
    public async Task Given_AuthenticatedStudent_When_Connecting_Then_ConnectionIsEstablished()
    {
        // Arrange
        await using var factory = new CanteenWebApplicationFactory();
        await using var connection = factory.CreateHubConnection(KeycloakRealmRoles.Student, subject: "student-123");

        // Act
        var connect = async () => await connection.StartAsync();

        // Assert
        await connect.Should().NotThrowAsync();
        connection.State.Should().Be(HubConnectionState.Connected);
    }

    [Fact]
    public async Task Given_NoToken_When_Connecting_Then_ConnectionIsRefused()
    {
        // Arrange: no role header => anonymous => the [Authorize] hub must reject.
        await using var factory = new CanteenWebApplicationFactory();
        await using var connection = factory.CreateHubConnection(role: null);

        // Act
        var connect = async () => await connection.StartAsync();

        // Assert
        await connect.Should().ThrowAsync<Exception>();
        connection.State.Should().Be(HubConnectionState.Disconnected);
    }
}

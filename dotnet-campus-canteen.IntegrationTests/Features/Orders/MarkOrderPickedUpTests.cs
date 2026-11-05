using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class MarkOrderPickedUpTests : OrderLifecycleTestBase
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 4, 11, 0, 0, TimeSpan.Zero));

    private HttpClient ClientAfter10() =>
        Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            var descriptors = s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList();
            foreach (var d in descriptors)
                s.Remove(d);
            s.AddSingleton<TimeProvider>(_clock);
        })).CreateClient();

    [Fact]
    public async Task Given_ReadyOrder_When_MarkingPickedUpAfter10_Then_Returns200AndPersistsPickedUp()
    {
        // Arrange (Client uses 09:00 for order creation)
        var id = await CreateConfirmedOrderAsync(Client);
        await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Act (Using client with clock at 11:00)
        var clientAfter10 = ClientAfter10();
        var response = await clientAfter10.PostAsync($"/api/v1/kitchen/orders/{id}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkOrderPickedUpResponse>();
        body.Should().Be(new MarkOrderPickedUpResponse(id, OrderStatus.PickedUp));
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public async Task Given_ReadyOrder_When_MarkingPickedUpBefore10_Then_Returns400PickupNotYetAllowed()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync(Client);
        await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Act (Client clock is at 09:00)
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Pickup is not allowed before");
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public async Task Given_CancelledOrder_When_MarkingPickedUpAfter10_Then_Returns400AndStaysCancelled()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync(Client);
        await Client.PostAsync($"/api/v1/student/orders/{id}/cancel", null);

        // Act
        var clientAfter10 = ClientAfter10();
        var response = await clientAfter10.PostAsync($"/api/v1/kitchen/orders/{id}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Can't mark Order as PickedUp when status is Cancelled");
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Cancelled);
    }
}

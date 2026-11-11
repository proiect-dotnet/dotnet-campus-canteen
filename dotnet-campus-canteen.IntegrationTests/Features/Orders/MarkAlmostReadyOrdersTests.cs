using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class MarkAlmostReadyOrdersTests : OrderLifecycleTestBase
{
    // Start at 09:30 so placing orders is allowed (< 10:00 cutoff)
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 3, 9, 30, 0, TimeSpan.Zero));

    // Same in-memory database as Client, but the app uses the fake clock instead of TimeProvider.System.
    private HttpClient ClientWithFakeClock() =>
        Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            var descriptors = s.Where(d => d.ServiceType == typeof(TimeProvider)).ToList();
            foreach (var d in descriptors)
                s.Remove(d);
            s.AddSingleton<TimeProvider>(_clock);
        })).CreateClient();

    [Fact]
    public async Task Given_ConfirmedOrderPastEstimatedTime_When_RunningCheck_Then_Returns200AndPersistsAlmostReadyNotReady()
    {
        // Arrange
        var client = ClientWithFakeClock();
        var id = await CreateConfirmedOrderAsync(client);
        _clock.Advance(TimeSpan.FromHours(1));

        // Act
        var response = await client.PostAsync("/api/v1/kitchen/orders/almost-ready/check", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkAlmostReadyOrdersResponse>();
        body!.CheckedAt.Should().Be(_clock.UtcNow);
        body.MarkedOrderIds.Should().Equal(id);
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.AlmostReady);
    }

    [Fact]
    public async Task Given_OrderJustConfirmed_When_RunningCheck_Then_Returns200WithNothingMarkedAndStaysCooking()
    {
        // Arrange
        var client = ClientWithFakeClock();
        var id = await CreateConfirmedOrderAsync(client);

        // Act
        var response = await client.PostAsync("/kitchen/orders/almost-ready/check", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkAlmostReadyOrdersResponse>();
        body!.MarkedOrderIds.Should().BeEmpty();
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_AlmostReadyOrder_When_KitchenMarksReady_Then_Returns200AndPersistsReady()
    {
        // Arrange
        var client = ClientWithFakeClock();
        var id = await CreateConfirmedOrderAsync(client);
        _clock.Advance(TimeSpan.FromHours(1));
        await client.PostAsync("/api/v1/kitchen/orders/almost-ready/check", null);

        // Act
        var response = await client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Ready);
    }
}

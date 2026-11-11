using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class ProcessExpiredOrdersTests : OrderLifecycleTestBase
{
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);

    private HttpClient ClientWithFakeClock() =>
        Factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<TimeProvider>(_clock))).CreateClient();

    [Fact]
    public async Task Given_ExpiredOrder_When_ProcessingExpiredOrders_Then_Returns200AndMarksOrderAsNoShow()
    {
        // Arrange
        var client = ClientWithFakeClock();
        var id = await CreatePlacedOrderAsync(client);

        // Advance clock past the pickup window (which was created for tomorrow 12:15 UTC)
        _clock.Advance(TimeSpan.FromDays(2));

        // Act
        var response = await client.PostAsync("/api/v1/orders/process-expired", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ProcessExpiredOrdersResponse>();
        body.Should().NotBeNull();
        body!.MarkedOrderIds.Should().Contain(id);

        var savedOrder = await FindOrderAsync(id);
        savedOrder.Should().NotBeNull();
        savedOrder!.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_UnexpiredOrder_When_ProcessingExpiredOrders_Then_DoesNotMarkAsNoShow()
    {
        // Arrange
        var client = ClientWithFakeClock();
        var id = await CreatePlacedOrderAsync(client);

        // Clock is still before the pickup window
        // Act
        var response = await client.PostAsync("/api/v1/orders/process-expired", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ProcessExpiredOrdersResponse>();
        body.Should().NotBeNull();
        body!.MarkedOrderIds.Should().NotContain(id);

        var savedOrder = await FindOrderAsync(id);
        savedOrder.Should().NotBeNull();
        savedOrder!.Status.Should().Be(OrderStatus.Placed);
    }
}

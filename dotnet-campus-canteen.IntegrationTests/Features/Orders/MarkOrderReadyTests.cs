using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.MarkOrderReady;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class MarkOrderReadyTests : OrderLifecycleTestBase
{
    [Fact]
    public async Task Given_ConfirmedOrder_When_KitchenMarksReady_Then_Returns200AndPersistsReady()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync();

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkOrderReadyResponse>();
        body.Should().Be(new MarkOrderReadyResponse(id, OrderStatus.Ready));
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public async Task Given_PlacedOrderNotConfirmed_When_KitchenMarksReady_Then_Returns400AndStaysPlaced()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync();

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Can't mark Order as Ready when status is Placed");
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Placed);
    }
}

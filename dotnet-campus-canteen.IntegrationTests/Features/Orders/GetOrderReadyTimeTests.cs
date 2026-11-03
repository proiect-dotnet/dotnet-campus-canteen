using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class GetOrderReadyTimeTests : OrderLifecycleTestBase
{
    [Fact]
    public async Task Given_ConfirmedOrder_When_StudentGetsReadyTime_Then_Returns200WithStoredInterval()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync();
        var saved = await FindOrderAsync(id);

        // Act
        var response = await Client.GetAsync($"/api/v1/student/orders/{id}/ready-time");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetOrderReadyTimeResponse>();
        body.Should().Be(new GetOrderReadyTimeResponse(id, OrderStatus.Cooking, saved!.ConfirmedAt, saved.EstimatedReadyFrom, saved.EstimatedReadyTo));
        body!.EstimatedReadyFrom.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_PlacedOrder_When_GettingReadyTime_Then_Returns200WithoutInterval()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/orders/{id}/ready-time");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetOrderReadyTimeResponse>();
        body.Should().Be(new GetOrderReadyTimeResponse(id, OrderStatus.Placed, null, null, null));
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_UnknownOrderId_When_GettingReadyTime_Then_Returns404()
    {
        // Act
        var response = await Client.GetAsync($"/api/v1/orders/{UnknownOrderId}/ready-time");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain(UnknownOrderId.ToString());
        (await FindOrderAsync(UnknownOrderId)).Should().BeNull();
    }
}

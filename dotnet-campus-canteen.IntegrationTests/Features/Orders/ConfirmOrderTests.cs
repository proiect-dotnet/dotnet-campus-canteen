using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.ConfirmOrder;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class ConfirmOrderTests : OrderLifecycleTestBase
{
    [Fact]
    public async Task Given_PlacedOrder_When_KitchenConfirms_Then_Returns200WithEstimatedIntervalAndPersistsCooking()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync();

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/confirm", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ConfirmOrderResponse>();
        body!.Status.Should().Be(OrderStatus.Cooking);
        body.EstimatedReadyFrom.Should().BeAfter(body.ConfirmedAt!.Value);
        body.EstimatedReadyTo.Should().BeAfter(body.EstimatedReadyFrom!.Value);

        var saved = await FindOrderAsync(id);
        saved!.Status.Should().Be(OrderStatus.Cooking);
        saved.EstimatedReadyFrom.Should().Be(body.EstimatedReadyFrom);
        saved.EstimatedReadyTo.Should().Be(body.EstimatedReadyTo);
    }

    [Fact]
    public async Task Given_AlreadyConfirmedOrder_When_KitchenConfirmsAgain_Then_Returns400AndKeepsFirstEstimate()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync();
        var before = await FindOrderAsync(id);

        // Act
        var response = await Client.PostAsync($"/kitchen/orders/{id}/confirm", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Can't confirm Order when status is Cooking");

        var saved = await FindOrderAsync(id);
        saved!.Status.Should().Be(OrderStatus.Cooking);
        saved.ConfirmedAt.Should().Be(before!.ConfirmedAt);
    }

    [Fact]
    public async Task Given_UnknownOrderId_When_KitchenConfirms_Then_Returns404()
    {
        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{UnknownOrderId}/confirm", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain(UnknownOrderId.ToString());
        (await FindOrderAsync(UnknownOrderId)).Should().BeNull();
    }
}

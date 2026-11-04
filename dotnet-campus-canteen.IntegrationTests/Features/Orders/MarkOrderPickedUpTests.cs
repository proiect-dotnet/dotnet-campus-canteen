using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class MarkOrderPickedUpTests : OrderLifecycleTestBase
{
    [Fact]
    public async Task Given_ReadyOrder_When_MarkingPickedUp_Then_Returns200AndPersistsPickedUp()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync();
        await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkOrderPickedUpResponse>();
        body.Should().Be(new MarkOrderPickedUpResponse(id, OrderStatus.PickedUp));
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public async Task Given_CancelledOrder_When_MarkingPickedUp_Then_Returns400AndStaysCancelled()
    {
        // Arrange
        var id = await CreatePlacedOrderAsync();
        await Client.PostAsync($"/api/v1/student/orders/{id}/cancel", null);

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/picked-up", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Can't mark Order as PickedUp when status is Cancelled");
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.Cancelled);
    }
}

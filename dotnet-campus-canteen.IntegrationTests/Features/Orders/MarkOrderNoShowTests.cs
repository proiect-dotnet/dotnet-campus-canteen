using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class MarkOrderNoShowTests : OrderLifecycleTestBase
{
    [Fact]
    public async Task Given_ReadyOrder_When_MarkingNoShow_Then_Returns200AndPersistsNoShow()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync();
        await Client.PostAsync($"/api/v1/kitchen/orders/{id}/ready", null);

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/no-show", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MarkOrderNoShowResponse>();
        body.Should().Be(new MarkOrderNoShowResponse(id, OrderStatus.NoShow));
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_PickedUpOrder_When_MarkingNoShow_Then_Returns400AndStaysPickedUp()
    {
        // Arrange
        var id = await CreateConfirmedOrderAsync();
        await Client.PostAsync($"/api/v1/kitchen/orders/{id}/picked-up", null);

        // Act
        var response = await Client.PostAsync($"/api/v1/kitchen/orders/{id}/no-show", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Can't mark Order as NoShow when status is PickedUp");
        (await FindOrderAsync(id))!.Status.Should().Be(OrderStatus.PickedUp);
    }
}

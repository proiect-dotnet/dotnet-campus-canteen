using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.GetOrderStatus;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using static dotnet_campus_canteen.Tests.Features.Orders.ReadyTimeTestData;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class GetOrderStatusHandlerTests
{
    private readonly FakeOrderRepository _repo = new();

    private GetOrderStatusHandler Handler() => new(_repo, NullLogger<GetOrderStatusHandler>.Instance);

    [Fact]
    public async Task Given_ExistingOrder_When_GettingStatus_Then_ReturnsOrderStatus()
    {
        // Arrange
        var order = APlacedOrder();
        _repo.Orders.Add(order);

        // Act
        var result = await Handler().HandleAsync(new GetOrderStatusQuery(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(order.Id);
        result.Value.Status.Should().Be(OrderStatus.Placed);
        result.Value.PickupWindow.Start.Should().Be(order.PickupWindow.Start);
        result.Value.PickupWindow.End.Should().Be(order.PickupWindow.End);
    }

    [Fact]
    public async Task Given_UnknownOrderId_When_GettingStatus_Then_ReturnsOrderNotFound()
    {
        // Act
        var result = await Handler().HandleAsync(new GetOrderStatusQuery(Guid.NewGuid()));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }
}

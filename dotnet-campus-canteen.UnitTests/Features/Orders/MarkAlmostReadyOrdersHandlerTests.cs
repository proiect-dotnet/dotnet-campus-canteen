using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders;
using dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static dotnet_campus_canteen.Tests.Features.Orders.ReadyTimeTestData;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class MarkAlmostReadyOrdersHandlerTests
{
    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakeTimeProvider _clock = new(Noon);
    private readonly MarkAlmostReadyOrdersHandler _handler;

    public MarkAlmostReadyOrdersHandlerTests()
    {
        var options = Options.Create(new ReadyTimeOptions { AlmostReadyThresholdMinutes = 3 });
        _handler = new MarkAlmostReadyOrdersHandler(_orderRepo, _clock, options, NullLogger<MarkAlmostReadyOrdersHandler>.Instance);
    }

    [Fact]
    public async Task Given_CookingOrderFarFromReadyTime_When_Checking_Then_OrderStaysCooking()
    {
        // Arrange
        var order = ACookingOrder(readyFromMinutes: 10);
        _orderRepo.Orders.Add(order);
        _clock.Advance(TimeSpan.FromMinutes(6));

        // Act
        var result = await _handler.HandleAsync(new MarkAlmostReadyOrdersCommand());

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.MarkedOrderIds.Should().BeEmpty();
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_CookingOrderWithinThreshold_When_Checking_Then_OrderBecomesAlmostReady()
    {
        // Arrange
        var order = ACookingOrder(readyFromMinutes: 10);
        _orderRepo.Orders.Add(order);
        _clock.Advance(TimeSpan.FromMinutes(7));

        // Act
        var result = await _handler.HandleAsync(new MarkAlmostReadyOrdersCommand());

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.CheckedAt.Should().Be(Noon.AddMinutes(7));
        result.Value.MarkedOrderIds.Should().ContainSingle().Which.Should().Be(order.Id);
        order.Status.Should().Be(OrderStatus.AlmostReady);
    }

    [Fact]
    public async Task Given_CookingOrderLongPastReadyTime_When_CheckingTwice_Then_OrderIsAlmostReadyAndNeverReady()
    {
        // Arrange
        var order = ACookingOrder(readyFromMinutes: 10);
        _orderRepo.Orders.Add(order);
        _clock.Advance(TimeSpan.FromHours(2));

        // Act
        await _handler.HandleAsync(new MarkAlmostReadyOrdersCommand());
        var second = await _handler.HandleAsync(new MarkAlmostReadyOrdersCommand());

        // Assert
        order.Status.Should().Be(OrderStatus.AlmostReady);
        second.Value.MarkedOrderIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_PlacedAndReadyOrders_When_Checking_Then_NeitherIsChanged()
    {
        // Arrange
        var placed = APlacedOrder();
        var ready = ACookingOrder();
        ready.MarkReady();
        _orderRepo.Orders.AddRange([placed, ready]);
        _clock.Advance(TimeSpan.FromHours(2));

        // Act
        var result = await _handler.HandleAsync(new MarkAlmostReadyOrdersCommand());

        // Assert
        result.Value.MarkedOrderIds.Should().BeEmpty();
        placed.Status.Should().Be(OrderStatus.Placed);
        ready.Status.Should().Be(OrderStatus.Ready);
    }
}

using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

public sealed class OrderNoShowTests
{
    private static readonly DateTime WindowStart = new(2026, 11, 3, 13, 0, 0);
    private static readonly DateTime WindowEnd = new(2026, 11, 3, 13, 15, 0);

    private static Order CreateTestOrder()
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;
        var window = PickupWindow.Create(WindowStart, WindowEnd).Value;
        return Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
    }

    [Fact]
    public void Given_OrderBeforePickupWindowEnd_When_MarkingAsNoShow_Then_FailsWithPickupWindowNotExpired()
    {
        // Arrange
        var order = CreateTestOrder();
        var clock = new FakeTimeProvider(new DateTimeOffset(WindowStart.AddMinutes(5), TimeSpan.Zero));

        // Act
        var result = order.MarkAsNoShow(clock);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PickupWindowNotExpired");
        order.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public void Given_OrderAtOrAfterPickupWindowEnd_When_MarkingAsNoShow_Then_SucceedsAndSetsStatusNoShow()
    {
        // Arrange
        var order = CreateTestOrder();
        var clock = new FakeTimeProvider(new DateTimeOffset(WindowEnd.AddMinutes(1), TimeSpan.Zero));

        // Act
        var result = order.MarkAsNoShow(clock);

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public void Given_NullTimeProvider_When_MarkingAsNoShow_Then_FailsWithInvalidTimeProvider()
    {
        // Arrange
        var order = CreateTestOrder();

        // Act
        var result = order.MarkAsNoShow(null!);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidTimeProvider");
    }

    [Fact]
    public void Given_CancelledOrder_When_MarkingAsNoShow_Then_FailsWithInvalidOrderStatusTransition()
    {
        // Arrange
        var order = CreateTestOrder();
        order.Cancel().IsSuccess.Should().BeTrue();
        var clock = new FakeTimeProvider(new DateTimeOffset(WindowEnd.AddMinutes(10), TimeSpan.Zero));

        // Act
        var result = order.MarkAsNoShow(clock);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void Given_PickedUpOrder_When_MarkingAsNoShow_Then_FailsWithInvalidOrderStatusTransition()
    {
        // Arrange
        var order = CreateTestOrder();
        order.MarkPickedUp().IsSuccess.Should().BeTrue();
        var clock = new FakeTimeProvider(new DateTimeOffset(WindowEnd.AddMinutes(10), TimeSpan.Zero));

        // Act
        var result = order.MarkAsNoShow(clock);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public void Given_OrderBeforePickupEnd_When_CheckingIsDueForNoShow_Then_ReturnsFalse()
    {
        // Arrange
        var order = CreateTestOrder();
        var now = new DateTimeOffset(WindowStart.AddMinutes(10), TimeSpan.Zero);

        // Act & Assert
        order.IsDueForNoShow(now).Should().BeFalse();
    }

    [Fact]
    public void Given_OrderAfterPickupEnd_When_CheckingIsDueForNoShow_Then_ReturnsTrue()
    {
        // Arrange
        var order = CreateTestOrder();
        var now = new DateTimeOffset(WindowEnd.AddSeconds(1), TimeSpan.Zero);

        // Act & Assert
        order.IsDueForNoShow(now).Should().BeTrue();
    }

    [Fact]
    public void Given_CancelledOrderAfterPickupEnd_When_CheckingIsDueForNoShow_Then_ReturnsFalse()
    {
        // Arrange
        var order = CreateTestOrder();
        order.Cancel().IsSuccess.Should().BeTrue();
        var now = new DateTimeOffset(WindowEnd.AddMinutes(5), TimeSpan.Zero);

        // Act & Assert
        order.IsDueForNoShow(now).Should().BeFalse();
    }
}

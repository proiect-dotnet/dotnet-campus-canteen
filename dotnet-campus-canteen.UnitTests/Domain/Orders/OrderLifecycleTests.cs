using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

public sealed class OrderLifecycleTests
{
    private static readonly DateTimeOffset ConfirmedAt = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Threshold = TimeSpan.FromMinutes(3);

    private static Order APlacedOrder()
    {
        var line = OrderLine.Create(Guid.Parse("00000000-0000-0000-0000-000000000011"), Guid.Parse("00000000-0000-0000-0000-000000000021"), 1, new Price(5m, Currency.EUR)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        return Order.Create(Guid.Parse("00000000-0000-0000-0000-000000000001"), Guid.Parse("00000000-0000-0000-0000-000000000002"), window, [line]).Value;
    }

    private static Order AConfirmedOrder()
    {
        var order = APlacedOrder();
        order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));
        return order;
    }

    private static Order AnAlmostReadyOrder()
    {
        var order = AConfirmedOrder();
        order.MarkAlmostReady();
        return order;
    }

    private static Order AReadyOrder()
    {
        var order = AConfirmedOrder();
        order.MarkReady();
        return order;
    }

    [Fact]
    public void Given_PlacedOrder_When_Confirming_Then_StatusIsCookingAndReadyIntervalIsSet()
    {
        // Arrange
        var order = APlacedOrder();

        // Act
        var result = order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cooking);
        order.ConfirmedAt.Should().Be(ConfirmedAt);
        order.EstimatedReadyFrom.Should().Be(ConfirmedAt.AddMinutes(10));
        order.EstimatedReadyTo.Should().Be(ConfirmedAt.AddMinutes(14));
    }

    [Fact]
    public void Given_CookingOrder_When_ConfirmingAgain_Then_ReturnsInvalidTransitionAndKeepsFirstEstimate()
    {
        // Arrange
        var order = AConfirmedOrder();

        // Act
        var result = order.Confirm(ConfirmedAt.AddMinutes(5), new ReadyTimeEstimate(1, 2));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.ConfirmedAt.Should().Be(ConfirmedAt);
        order.EstimatedReadyFrom.Should().Be(ConfirmedAt.AddMinutes(10));
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(8, 4)]
    public void Given_InvalidEstimate_When_Confirming_Then_ReturnsInvalidReadyTimeEstimateAndStaysPlaced(double from, double to)
    {
        // Arrange
        var order = APlacedOrder();

        // Act
        var result = order.Confirm(ConfirmedAt, new ReadyTimeEstimate(from, to));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidReadyTimeEstimate");
        order.Status.Should().Be(OrderStatus.Placed);
        order.ConfirmedAt.Should().BeNull();
    }

    [Fact]
    public void Given_CookingOrder_When_MarkingAlmostReady_Then_StatusIsAlmostReady()
    {
        // Arrange
        var order = AConfirmedOrder();

        // Act
        var result = order.MarkAlmostReady();

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.AlmostReady);
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkingAlmostReady_Then_ReturnsInvalidTransitionAndStaysPlaced()
    {
        // Arrange
        var order = APlacedOrder();

        // Act
        var result = order.MarkAlmostReady();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public void Given_ReadyOrder_When_MarkingAlmostReady_Then_ReturnsInvalidTransitionAndStaysReady()
    {
        // Arrange
        var order = AReadyOrder();

        // Act
        var result = order.MarkAlmostReady();

        // Assert
        result.IsFailure.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public void Given_AlmostReadyOrder_When_MarkingReady_Then_StatusIsReady()
    {
        // Arrange
        var order = AnAlmostReadyOrder();

        // Act
        var result = order.MarkReady();

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public void Given_AlmostReadyOrder_When_MarkingPickedUp_Then_StatusIsPickedUp()
    {
        // Arrange
        var order = AnAlmostReadyOrder();

        // Act
        var result = order.MarkPickedUp();

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.PickedUp);
    }

    [Fact]
    public void Given_ReadyOrder_When_MarkingNoShow_Then_StatusIsNoShow()
    {
        // Arrange
        var order = AReadyOrder();

        // Act
        var result = order.MarkNoShow();

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public void Given_AlmostReadyOrder_When_MarkingNoShow_Then_ReturnsInvalidTransitionAndStaysAlmostReady()
    {
        // Arrange
        var order = AnAlmostReadyOrder();

        // Act
        var result = order.MarkNoShow();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.AlmostReady);
    }

    [Fact]
    public void Given_AlmostReadyOrder_When_Cancelling_Then_ReturnsInvalidTransitionAndStaysAlmostReady()
    {
        // Arrange
        var order = AnAlmostReadyOrder();

        // Act
        var result = order.Cancel();

        // Assert
        result.IsFailure.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.AlmostReady);
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(10, true)]
    [InlineData(30, true)]
    public void Given_CookingOrderReadyFromMinute10_When_CheckingDueAtMinute_Then_IsDueOnlyWithinThreshold(int minutesAfterConfirm, bool expected)
    {
        // Arrange
        var order = AConfirmedOrder();

        // Act
        var due = order.IsDueForAlmostReady(ConfirmedAt.AddMinutes(minutesAfterConfirm), Threshold);

        // Assert
        due.Should().Be(expected);
    }

    [Fact]
    public void Given_PlacedOrderWithoutEstimate_When_CheckingDue_Then_IsNotDue()
    {
        // Arrange
        var order = APlacedOrder();

        // Act
        var due = order.IsDueForAlmostReady(ConfirmedAt.AddHours(5), Threshold);

        // Assert
        due.Should().BeFalse();
    }

    [Fact]
    public void Given_AlmostReadyOrder_When_CheckingDue_Then_IsNotDueAgain()
    {
        // Arrange
        var order = AnAlmostReadyOrder();

        // Act
        var due = order.IsDueForAlmostReady(ConfirmedAt.AddHours(5), Threshold);

        // Assert
        due.Should().BeFalse();
    }
}

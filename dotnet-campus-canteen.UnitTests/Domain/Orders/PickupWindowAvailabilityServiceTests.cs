using FluentAssertions;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

public sealed class PickupWindowAvailabilityServiceTests
{
    private static Order CreateOrderWithWindow(PickupWindow window, OrderStatus status = OrderStatus.Placed)
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
        if (status == OrderStatus.Cancelled)
        {
            order.Cancel();
        }
        else if (status == OrderStatus.PickedUp)
        {
            order.MarkPickedUp();
        }
        else if (status == OrderStatus.NoShow)
        {
            order.MarkNoShow();
        }
        return order;
    }

    [Fact]
    public void Given_WindowWithFewerThanCapacityOrders_When_CheckingIfCrowded_Then_ReturnsFalse()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var orders = Enumerable.Range(0, 19)
            .Select(_ => CreateOrderWithWindow(window))
            .ToList();

        var isCrowded = PickupWindowAvailabilityService.IsWindowCrowded(window, orders, maxOrdersPerWindow: 20);

        isCrowded.Should().BeFalse();
    }

    [Fact]
    public void Given_WindowWithCapacityOrders_When_CheckingIfCrowded_Then_ReturnsTrue()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var orders = Enumerable.Range(0, 20)
            .Select(_ => CreateOrderWithWindow(window))
            .ToList();

        var isCrowded = PickupWindowAvailabilityService.IsWindowCrowded(window, orders, maxOrdersPerWindow: 20);

        isCrowded.Should().BeTrue();
    }

    [Fact]
    public void Given_WindowWithMoreThanCapacityOrders_When_CheckingIfCrowded_Then_ReturnsTrue()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var orders = Enumerable.Range(0, 25)
            .Select(_ => CreateOrderWithWindow(window))
            .ToList();

        var isCrowded = PickupWindowAvailabilityService.IsWindowCrowded(window, orders, maxOrdersPerWindow: 20);

        isCrowded.Should().BeTrue();
    }

    [Fact]
    public void Given_CancelledOrdersInWindow_When_CheckingIfCrowded_Then_DoesNotCountCancelledOrders()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var orders = Enumerable.Range(0, 19)
            .Select(_ => CreateOrderWithWindow(window, OrderStatus.Placed))
            .Concat(Enumerable.Range(0, 5).Select(_ => CreateOrderWithWindow(window, OrderStatus.Cancelled)))
            .ToList();

        var isCrowded = PickupWindowAvailabilityService.IsWindowCrowded(window, orders, maxOrdersPerWindow: 20);

        isCrowded.Should().BeFalse();
    }

    [Fact]
    public void Given_CrowdedWindow_When_FindingClosestWindow_Then_PrefersLaterWindowOverEarlierOnTie()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var orders = Enumerable.Range(0, 20)
            .Select(_ => CreateOrderWithWindow(window))
            .ToList();

        var closest = PickupWindowAvailabilityService.FindClosestAvailableWindow(
            window, orders, maxOrdersPerWindow: 20, referenceTime: baseTime.AddHours(-1));

        closest.Should().NotBeNull();
        closest!.Start.Should().Be(baseTime.AddMinutes(15));
        closest.End.Should().Be(baseTime.AddMinutes(30));
    }

    [Fact]
    public void Given_CrowdedWindowAndLaterWindowAlsoCrowded_When_FindingClosestWindow_Then_ReturnsEarlierWindow()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        var laterWindow = PickupWindow.Create(baseTime.AddMinutes(15), baseTime.AddMinutes(30)).Value;

        var orders = Enumerable.Range(0, 20)
            .Select(_ => CreateOrderWithWindow(window))
            .Concat(Enumerable.Range(0, 20).Select(_ => CreateOrderWithWindow(laterWindow)))
            .ToList();

        var closest = PickupWindowAvailabilityService.FindClosestAvailableWindow(
            window, orders, maxOrdersPerWindow: 20, referenceTime: baseTime.AddHours(-1));

        closest.Should().NotBeNull();
        closest!.Start.Should().Be(baseTime.AddMinutes(-15));
        closest.End.Should().Be(baseTime);
    }

    [Fact]
    public void Given_CrowdedWindowAndBothAdjacentWindowsCrowded_When_FindingClosestWindow_Then_ReturnsNextClosest()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        var plus15 = PickupWindow.Create(baseTime.AddMinutes(15), baseTime.AddMinutes(30)).Value;
        var minus15 = PickupWindow.Create(baseTime.AddMinutes(-15), baseTime).Value;

        var orders = Enumerable.Range(0, 20).Select(_ => CreateOrderWithWindow(window))
            .Concat(Enumerable.Range(0, 20).Select(_ => CreateOrderWithWindow(plus15)))
            .Concat(Enumerable.Range(0, 20).Select(_ => CreateOrderWithWindow(minus15)))
            .ToList();

        var closest = PickupWindowAvailabilityService.FindClosestAvailableWindow(
            window, orders, maxOrdersPerWindow: 20, referenceTime: baseTime.AddHours(-1));

        closest.Should().NotBeNull();
        closest!.Start.Should().Be(baseTime.AddMinutes(30));
        closest.End.Should().Be(baseTime.AddMinutes(45));
    }

    [Fact]
    public void Given_EarlierWindowInPastRelativeToNow_When_FindingClosestWindow_Then_SkipsPastWindow()
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;
        var plus15 = PickupWindow.Create(baseTime.AddMinutes(15), baseTime.AddMinutes(30)).Value;

        // Both base window and +15 are full
        var orders = Enumerable.Range(0, 20).Select(_ => CreateOrderWithWindow(window))
            .Concat(Enumerable.Range(0, 20).Select(_ => CreateOrderWithWindow(plus15)))
            .ToList();

        // Reference time is 11:50, so earlier window 11:45-12:00 has started in the past
        var referenceTime = baseTime.AddMinutes(-10);

        var closest = PickupWindowAvailabilityService.FindClosestAvailableWindow(
            window, orders, maxOrdersPerWindow: 20, referenceTime: referenceTime);

        closest.Should().NotBeNull();
        // Since 11:45 is < 11:50, it must skip -15 and pick +30 (12:30)
        closest!.Start.Should().Be(baseTime.AddMinutes(30));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(25)]
    public void Given_CustomCapacityThreshold_When_CheckingCrowdedness_Then_RespectsCustomCapacity(int capacity)
    {
        var baseTime = DateTime.Today.AddHours(12);
        var window = PickupWindow.Create(baseTime, baseTime.AddMinutes(15)).Value;

        var orders = Enumerable.Range(0, capacity)
            .Select(_ => CreateOrderWithWindow(window))
            .ToList();

        var isCrowdedAtLimit = PickupWindowAvailabilityService.IsWindowCrowded(window, orders, maxOrdersPerWindow: capacity);
        var isCrowdedBelowLimit = PickupWindowAvailabilityService.IsWindowCrowded(window, orders.Take(capacity - 1).ToList(), maxOrdersPerWindow: capacity);

        isCrowdedAtLimit.Should().BeTrue();
        isCrowdedBelowLimit.Should().BeFalse();
    }
}

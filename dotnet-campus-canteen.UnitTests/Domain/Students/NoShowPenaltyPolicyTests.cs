using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Students;

public sealed class NoShowPenaltyPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    private static Order CreateNoShowOrder(Guid studentId, DateTimeOffset noShowAt)
    {
        var pickupStart = noShowAt.UtcDateTime.AddMinutes(-30);
        var window = PickupWindow.Create(pickupStart, pickupStart.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;
        var order = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;
        order.MarkNoShow(noShowAt).IsSuccess.Should().BeTrue();
        return order;
    }

    [Fact]
    public void Given_StudentWith2NoShowsInLast30Days_When_CheckingEligibility_Then_CanPlaceOrders()
    {
        // Arrange
        var clock = new FakeTimeProvider(Now);
        var student = Student.Create(Guid.NewGuid(), "Ana", "Popescu", "0712345678").Value;
        IReadOnlyList<Order> orders =
        [
            CreateNoShowOrder(student.Id, Now.AddDays(-10)),
            CreateNoShowOrder(student.Id, Now.AddDays(-2))
        ];

        // Act
        var status = student.GetPenaltyStatus(orders, clock);
        var eligibility = student.EnsureEligibleForOrder(orders, clock);

        // Assert
        status.IsRestricted.Should().BeFalse();
        status.NoShowCountLast30Days.Should().Be(2);
        status.RestrictedUntil.Should().BeNull();
        eligibility.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Given_StudentWith3NoShowsInLast30Days_When_CheckingEligibility_Then_IsBlockedFor7DaysFromLastNoShow()
    {
        // Arrange
        var clock = new FakeTimeProvider(Now);
        var student = Student.Create(Guid.NewGuid(), "Ana", "Popescu", "0712345678").Value;
        var lastNoShowAt = Now.AddDays(-1);
        IReadOnlyList<Order> orders =
        [
            CreateNoShowOrder(student.Id, Now.AddDays(-12)),
            CreateNoShowOrder(student.Id, Now.AddDays(-5)),
            CreateNoShowOrder(student.Id, lastNoShowAt)
        ];

        var expectedRestrictedUntil = lastNoShowAt.AddDays(7);

        // Act
        var status = student.GetPenaltyStatus(orders, clock);
        var eligibility = student.EnsureEligibleForOrder(orders, clock);

        // Assert
        status.IsRestricted.Should().BeTrue();
        status.NoShowCountLast30Days.Should().Be(3);
        status.RestrictedUntil.Should().Be(expectedRestrictedUntil);

        eligibility.IsFailure.Should().BeTrue();
        eligibility.Error!.Code.Should().Be("StudentSuspendedDueToNoShows");
        eligibility.Error.Message.Should().Contain(expectedRestrictedUntil.ToString("O"));
    }

    [Fact]
    public void Given_StudentWith3NoShowsAnd8DaysElapsedSinceLastNoShow_When_CheckingEligibility_Then_RestrictionExpiredAndCanPlaceOrders()
    {
        // Arrange
        var clock = new FakeTimeProvider(Now);
        var student = Student.Create(Guid.NewGuid(), "Ana", "Popescu", "0712345678").Value;
        IReadOnlyList<Order> orders =
        [
            CreateNoShowOrder(student.Id, Now.AddDays(-20)),
            CreateNoShowOrder(student.Id, Now.AddDays(-14)),
            CreateNoShowOrder(student.Id, Now.AddDays(-8))
        ];

        // Act
        var status = student.GetPenaltyStatus(orders, clock);
        var eligibility = student.EnsureEligibleForOrder(orders, clock);

        // Assert
        status.IsRestricted.Should().BeFalse();
        status.NoShowCountLast30Days.Should().Be(3);
        status.RestrictedUntil.Should().BeNull();
        eligibility.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Given_StudentWith3NoShowsWhereOneIsOlderThan30Days_When_CheckingEligibility_Then_Only2ActiveAndCanPlaceOrders()
    {
        // Arrange
        var clock = new FakeTimeProvider(Now);
        var student = Student.Create(Guid.NewGuid(), "Ana", "Popescu", "0712345678").Value;
        IReadOnlyList<Order> orders =
        [
            CreateNoShowOrder(student.Id, Now.AddDays(-31)),
            CreateNoShowOrder(student.Id, Now.AddDays(-10)),
            CreateNoShowOrder(student.Id, Now.AddDays(-1))
        ];

        // Act
        var status = student.GetPenaltyStatus(orders, clock);
        var eligibility = student.EnsureEligibleForOrder(orders, clock);

        // Assert
        status.IsRestricted.Should().BeFalse();
        status.NoShowCountLast30Days.Should().Be(2);
        status.RestrictedUntil.Should().BeNull();
        eligibility.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Given_NonNoShowOrders_When_EvaluatingPolicy_Then_OnlyCountsNoShowOrders()
    {
        // Arrange
        var clock = new FakeTimeProvider(Now);
        var student = Student.Create(Guid.NewGuid(), "Ana", "Popescu", "0712345678").Value;
        var window = PickupWindow.Create(Now.UtcDateTime.AddHours(1), Now.UtcDateTime.AddHours(1).AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;

        var pickedUpOrder = Order.Create(Guid.NewGuid(), student.Id, window, [line]).Value;
        pickedUpOrder.MarkPickedUp();
        var cancelledOrder = Order.Create(Guid.NewGuid(), student.Id, window, [line]).Value;
        cancelledOrder.Cancel();

        IReadOnlyList<Order> orders =
        [
            CreateNoShowOrder(student.Id, Now.AddDays(-3)),
            CreateNoShowOrder(student.Id, Now.AddDays(-1)),
            pickedUpOrder,
            cancelledOrder
        ];

        // Act
        var status = student.GetPenaltyStatus(orders, clock);

        // Assert
        status.IsRestricted.Should().BeFalse();
        status.NoShowCountLast30Days.Should().Be(2);
        status.RestrictedUntil.Should().BeNull();
    }

    [Fact]
    public void Given_NullTimeProvider_When_CheckingEligibility_Then_ReturnsInvalidTimeProviderError()
    {
        // Arrange
        var student = Student.Create(Guid.NewGuid(), "Ana", "Popescu", "0712345678").Value;

        // Act
        var result = student.EnsureEligibleForOrder([], null!);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidTimeProvider");
    }
}

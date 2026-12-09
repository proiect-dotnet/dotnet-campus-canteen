using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Orders;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

public sealed class OrderFeedbackTests
{
    private static Order CreateOrderWithStatus(Guid studentId, Guid menuItemId, OrderStatus status)
    {
        var start = DateTime.UtcNow.AddDays(1);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), menuItemId, 2, new Price(10m, Currency.RON)).Value;
        var order = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;

        if (status == OrderStatus.PickedUp)
        {
            order.Confirm(DateTimeOffset.UtcNow, new ReadyTimeEstimate(10, 14));
            order.MarkReady();
            order.MarkPickedUp();
        }
        else if (status == OrderStatus.Cancelled)
        {
            order.Cancel();
        }

        return order;
    }

    [Fact]
    public void Given_PickedUpOrderAndValidScore_When_CreatingFeedback_Then_SucceedsAndTrimsComment()
    {
        var studentId = Guid.NewGuid();
        var order = CreateOrderWithStatus(studentId, Guid.NewGuid(), OrderStatus.PickedUp);

        var result = OrderFeedback.Create(Guid.NewGuid(), order, studentId, 5, "  Foarte bun!  ");

        result.IsSuccess.Should().BeTrue();
        result.Value.Score.Should().Be(5);
        result.Value.Comment.Should().Be("Foarte bun!");
        result.Value.OrderId.Should().Be(order.Id);
        result.Value.StudentId.Should().Be(studentId);
    }

    [Fact]
    public void Given_NonPickedUpOrder_When_CreatingFeedback_Then_FailsWithInvalidOrderStatusForFeedback()
    {
        var studentId = Guid.NewGuid();
        var order = CreateOrderWithStatus(studentId, Guid.NewGuid(), OrderStatus.Placed);

        var result = OrderFeedback.Create(Guid.NewGuid(), order, studentId, 4, "Ok");

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusForFeedback");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void Given_OutOfRangeScore_When_CreatingFeedback_Then_FailsWithInvalidFeedbackScore(int score)
    {
        var studentId = Guid.NewGuid();
        var order = CreateOrderWithStatus(studentId, Guid.NewGuid(), OrderStatus.PickedUp);

        var result = OrderFeedback.Create(Guid.NewGuid(), order, studentId, score, null);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidFeedbackScore");
    }

    [Fact]
    public void Given_CommentOver500Characters_When_CreatingFeedback_Then_FailsWithInvalidFeedbackComment()
    {
        var studentId = Guid.NewGuid();
        var order = CreateOrderWithStatus(studentId, Guid.NewGuid(), OrderStatus.PickedUp);

        var result = OrderFeedback.Create(Guid.NewGuid(), order, studentId, 4, new string('a', 501));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidFeedbackComment");
    }

    [Fact]
    public void Given_DifferentStudent_When_CreatingFeedback_Then_FailsWithForbiddenOrderFeedback()
    {
        var order = CreateOrderWithStatus(Guid.NewGuid(), Guid.NewGuid(), OrderStatus.PickedUp);

        var result = OrderFeedback.Create(Guid.NewGuid(), order, Guid.NewGuid(), 4, null);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("ForbiddenOrderFeedback");
    }

    [Fact]
    public void Given_PickedUpOrdersWithFeedback_When_AggregatingRatings_Then_ComputesRoundedAverageAndCount()
    {
        var burgerId = Guid.NewGuid();
        var soupId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();

        var o1 = CreateOrderWithStatus(s1, burgerId, OrderStatus.PickedUp);
        var o2 = CreateOrderWithStatus(s2, burgerId, OrderStatus.PickedUp);
        var o3 = CreateOrderWithStatus(s1, soupId, OrderStatus.Placed); // ignored (not PickedUp)

        var fb1 = OrderFeedback.Create(Guid.NewGuid(), o1, s1, 5, null).Value;
        var fb2 = OrderFeedback.Create(Guid.NewGuid(), o2, s2, 4, null).Value;

        var stats = MenuItemRatingAggregator.Compute([o1, o2, o3], [fb1, fb2]);

        stats.Should().ContainKey(burgerId);
        stats[burgerId].AverageRating.Should().Be(4.5);
        stats[burgerId].RatingCount.Should().Be(2);
        stats.Should().NotContainKey(soupId);
    }
}

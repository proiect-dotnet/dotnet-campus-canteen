using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Students;

public sealed class GetStudentPenaltyStatusHandlerTests
{
    private readonly FakeStudentRepository _studentRepo = new();
    private readonly FakeOrderRepository _orderRepo = new();

    private GetStudentPenaltyStatusHandler CreateHandler(FakeTimeProvider clock) =>
        new(_studentRepo, _orderRepo, clock, NullLogger<GetStudentPenaltyStatusHandler>.Instance);

    private static Order CreateNoShowOrder(Guid studentId, DateTimeOffset noShowAt)
    {
        var start = noShowAt.UtcDateTime.AddMinutes(-30);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;
        var order = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;
        order.MarkNoShow(noShowAt);
        return order;
    }

    [Fact]
    public async Task Given_UnknownStudent_When_HandlingQuery_Then_ReturnsStudentNotFound()
    {
        // Arrange
        var clock = FakeTimeProvider.BeforeCutoff();
        var handler = CreateHandler(clock);

        // Act
        var result = await handler.HandleAsync(new GetStudentPenaltyStatusQuery(Guid.NewGuid()));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("StudentNotFound");
    }

    [Fact]
    public async Task Given_StudentWith3RecentNoShows_When_HandlingQuery_Then_ReturnsRestrictedStatus()
    {
        // Arrange
        var clock = FakeTimeProvider.BeforeCutoff();
        var now = clock.GetUtcNow();
        var student = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "0700000001").Value;
        _studentRepo.Students.Add(student);

        var lastNoShow = now.AddDays(-2);
        _orderRepo.Orders.Add(CreateNoShowOrder(student.Id, now.AddDays(-10)));
        _orderRepo.Orders.Add(CreateNoShowOrder(student.Id, now.AddDays(-5)));
        _orderRepo.Orders.Add(CreateNoShowOrder(student.Id, lastNoShow));

        var handler = CreateHandler(clock);

        // Act
        var result = await handler.HandleAsync(new GetStudentPenaltyStatusQuery(student.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsRestricted.Should().BeTrue();
        result.Value.NoShowCountLast30Days.Should().Be(3);
        result.Value.RestrictedUntil.Should().Be(lastNoShow.AddDays(7));
    }

    [Fact]
    public async Task Given_StudentWith2RecentAnd1ExpiredNoShow_When_HandlingQuery_Then_ReturnsNotRestrictedWithCount2()
    {
        // Arrange
        var clock = FakeTimeProvider.BeforeCutoff();
        var now = clock.GetUtcNow();
        var student = Student.Create(Guid.NewGuid(), "Ada", "Lovelace", "0700000001").Value;
        _studentRepo.Students.Add(student);

        _orderRepo.Orders.Add(CreateNoShowOrder(student.Id, now.AddDays(-35)));
        _orderRepo.Orders.Add(CreateNoShowOrder(student.Id, now.AddDays(-10)));
        _orderRepo.Orders.Add(CreateNoShowOrder(student.Id, now.AddDays(-1)));

        var handler = CreateHandler(clock);

        // Act
        var result = await handler.HandleAsync(new GetStudentPenaltyStatusQuery(student.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsRestricted.Should().BeFalse();
        result.Value.NoShowCountLast30Days.Should().Be(2);
        result.Value.RestrictedUntil.Should().BeNull();
    }
}

using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>Builds PickedUp orders with feedback for the rating insight tests.</summary>
public static class RatingTestData
{
    public static MenuItem AMenuItem(int number, string? name = null) =>
        MenuItem.Create(
            Guid.Parse($"00000000-0000-0000-0000-{number:D12}"),
            new Price(10m, Currency.RON),
            name ?? $"Dish {number}",
            ingredients: [Ingredient.Rice]).Value;

    public static Order APickedUpOrder(Guid studentId, params Guid[] menuItemIds) =>
        APickedUpOrderWithQuantities(studentId, menuItemIds.Select(id => (id, 1)).ToArray());

    public static Order APickedUpOrderWithQuantities(Guid studentId, params (Guid MenuItemId, int Quantity)[] lines)
    {
        var start = new DateTime(2026, 12, 10, 12, 0, 0);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var orderLines = lines
            .Select(l => OrderLine.Create(Guid.NewGuid(), l.MenuItemId, l.Quantity, new Price(10m, Currency.RON)).Value)
            .ToList();
        var order = Order.Create(Guid.NewGuid(), studentId, window, orderLines).Value;
        order.Confirm(new DateTimeOffset(start.AddHours(-1), TimeSpan.Zero), new ReadyTimeEstimate(10, 14));
        order.MarkReady();
        order.MarkPickedUp();
        return order;
    }

    public static OrderFeedback AFeedback(Order order, int score, DateTimeOffset createdAt, string? comment = null) =>
        OrderFeedback.Create(Guid.NewGuid(), order, order.StudentId, score, comment, new FakeTimeProvider(createdAt)).Value;

    /// <summary>Adds one PickedUp order with one dish and its feedback to the fakes.</summary>
    public static void AddRating(
        FakeOrderRepository orders,
        FakeOrderFeedbackRepository feedbacks,
        Guid menuItemId,
        int score,
        DateTimeOffset createdAt,
        string? comment = null)
    {
        var order = APickedUpOrder(Guid.NewGuid(), menuItemId);
        orders.Orders.Add(order);
        feedbacks.AddAsync(AFeedback(order, score, createdAt, comment)).GetAwaiter().GetResult();
    }
}

/// <summary>Fake clock with a configurable local time zone, to prove UTC-based rules ignore the zone.</summary>
public sealed class ZonedFakeTimeProvider : TimeProvider
{
    private readonly TimeZoneInfo _zone;

    public ZonedFakeTimeProvider(DateTimeOffset utcNow, TimeSpan offset)
    {
        UtcNow = utcNow;
        _zone = TimeZoneInfo.CreateCustomTimeZone($"Test{offset}", offset, $"Test {offset}", $"Test {offset}");
    }

    public DateTimeOffset UtcNow { get; private set; }

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override TimeZoneInfo LocalTimeZone => _zone;

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}

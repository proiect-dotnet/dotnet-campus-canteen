using FluentAssertions;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Tests.Domain.Offers;

/// <summary>Builds NoShow orders and offers for the offer tests. Times are UTC; the local zone is UTC.</summary>
public static class OfferTestData
{
    public static readonly DateTime PickupStart = new(2026, 12, 9, 12, 0, 0);
    public static readonly DateTimeOffset NoShowAt = new(2026, 12, 9, 12, 20, 0, TimeSpan.Zero);

    public static Order NoShowOrder(Guid studentId, DateTimeOffset? noShowAt, params (Guid MenuItemId, int Quantity, decimal UnitPrice)[] lines)
    {
        var order = PlacedOrder(studentId, PickupStart, lines);
        order.MarkNoShow(noShowAt).IsSuccess.Should().BeTrue();
        return order;
    }

    public static Order NoShowOrder(Guid studentId, params (Guid MenuItemId, int Quantity, decimal UnitPrice)[] lines) =>
        NoShowOrder(studentId, NoShowAt, lines);

    public static Order PlacedOrder(Guid studentId, DateTime pickupStart, params (Guid MenuItemId, int Quantity, decimal UnitPrice)[] lines)
    {
        var orderLines = lines
            .Select(l => OrderLine.Create(Guid.NewGuid(), l.MenuItemId, l.Quantity, new Price(l.UnitPrice, Currency.EUR)).Value)
            .ToList();
        var window = PickupWindow.Create(pickupStart, pickupStart.AddMinutes(15)).Value;
        return Order.Create(Guid.NewGuid(), studentId, window, orderLines).Value;
    }

    public static LastMinuteOffer SingleOffer(Order order, int discountPercent = 50, int durationMinutes = 60) =>
        LastMinuteOfferPolicy.CreateOffers(order, discountPercent, TimeSpan.FromMinutes(durationMinutes), TimeZoneInfo.Utc).Single();
}

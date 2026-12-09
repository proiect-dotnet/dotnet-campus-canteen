using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.Offers;

/// <summary>
/// Rules for last-minute offers made from uncollected orders:
/// every line of a NoShow order becomes one offer, at a discount, from the moment the order was
/// marked NoShow until <c>duration</c> later, and never past the end of that (local) day.
/// </summary>
public static class LastMinuteOfferPolicy
{
  public const int DefaultDiscountPercent = 50;
  public const int MinDiscountPercent = 1;
  public const int MaxDiscountPercent = 90;

  public const int DefaultOfferDurationMinutes = 60;
  public const int MinOfferDurationMinutes = 5;
  public const int MaxOfferDurationMinutes = 240;

  public static Price CalculateOfferPrice(Price originalPrice, int discountPercent)
  {
    ArgumentNullException.ThrowIfNull(originalPrice);
    var discounted = originalPrice.Value * (100 - discountPercent) / 100m;
    return new Price(Math.Round(discounted, 2, MidpointRounding.AwayFromZero), originalPrice.Currency);
  }

  public static IReadOnlyList<LastMinuteOffer> CreateOffers(
    Order order,
    int discountPercent,
    TimeSpan duration,
    TimeZoneInfo localZone)
  {
    ArgumentNullException.ThrowIfNull(order);
    ArgumentNullException.ThrowIfNull(localZone);

    if (order.Status != OrderStatus.NoShow)
    {
      return [];
    }

    var noShowAt = order.GetNoShowTimestamp();
    var expiresAt = Min(noShowAt + duration, EndOfLocalDay(noShowAt, localZone));

    return order.Lines
      .Select(line =>
      {
        var originalPrice = new Price(line.UnitPrice.Value * line.Quantity, line.UnitPrice.Currency);
        return new LastMinuteOffer(
          line.Id,
          order.Id,
          order.StudentId,
          line.MenuItemId,
          line.Quantity,
          line.RemovedIngredients.ToList().AsReadOnly(),
          originalPrice,
          CalculateOfferPrice(originalPrice, discountPercent),
          noShowAt,
          expiresAt);
      })
      .ToList()
      .AsReadOnly();
  }

  /// <summary>
  /// Checks the rules that depend on who claims and when. Whether someone else already took the
  /// offer is decided by the database (unique index on the source line), not here.
  /// </summary>
  public static Result EnsureClaimable(LastMinuteOffer offer, Guid studentId, DateTimeOffset now)
  {
    ArgumentNullException.ThrowIfNull(offer);

    if (studentId == Guid.Empty)
    {
      return Result.Failure(new Error("InvalidOfferClaim", "Student ID cannot be empty"));
    }

    if (offer.OwnerStudentId == studentId)
    {
      return Result.Failure(new Error("OfferOwnOrderNotAllowed", "You cannot claim an offer made from your own uncollected order"));
    }

    if (!offer.IsAvailableAt(now))
    {
      return Result.Failure(new Error("OfferExpiredConflict", $"This offer is no longer available | Expired At: {offer.ExpiresAt:s}"));
    }

    return Result.Success();
  }

  private static DateTimeOffset EndOfLocalDay(DateTimeOffset instant, TimeZoneInfo localZone)
  {
    var local = TimeZoneInfo.ConvertTime(instant, localZone);
    var nextMidnight = local.Date.AddDays(1);
    return new DateTimeOffset(nextMidnight, localZone.GetUtcOffset(nextMidnight));
  }

  private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a <= b ? a : b;
}

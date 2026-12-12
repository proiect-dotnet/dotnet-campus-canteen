using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.Offers;

public static class FoodRescueCalculator
{
  /// <summary>
  /// Counts portions of NoShow orders whose pickup window starts on <paramref name="date"/>
  /// (the same day rule as the daily report). A portion is "saved" once another student claimed it.
  /// </summary>
  public static FoodRescueSummary Summarize(DateOnly date, IEnumerable<Order> orders, IEnumerable<OfferClaim> claims)
  {
    ArgumentNullException.ThrowIfNull(orders);
    ArgumentNullException.ThrowIfNull(claims);

    var noShowOrders = orders
      .Where(o => o.Status == OrderStatus.NoShow && DateOnly.FromDateTime(o.PickupWindow.Start) == date)
      .ToList();
    var noShowOrderIds = noShowOrders.Select(o => o.Id).ToHashSet();
    var dayClaims = claims.Where(c => noShowOrderIds.Contains(c.SourceOrderId)).ToList();

    var noShowPortions = noShowOrders.Sum(o => o.Lines.Sum(l => l.Quantity));
    var savedPortions = dayClaims.Sum(c => c.Quantity);
    var pickedUpPortions = dayClaims.Where(c => c.Status == OfferClaimStatus.PickedUp).Sum(c => c.Quantity);
    var wastedPortions = Math.Max(0, noShowPortions - savedPortions);
    var savedPercent = noShowPortions == 0
      ? 0
      : (int)Math.Round(100.0 * savedPortions / noShowPortions, MidpointRounding.AwayFromZero);

    return new FoodRescueSummary(date, noShowPortions, savedPortions, pickedUpPortions, wastedPortions, savedPercent);
  }
}

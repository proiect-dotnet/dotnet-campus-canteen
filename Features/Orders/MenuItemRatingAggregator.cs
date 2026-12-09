using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders;

public readonly record struct MenuItemRatingStats(double? AverageRating, int RatingCount);

/// <summary>
/// Computes per-menu-item average rating (rounded to 1 decimal place) and rating count
/// from PickedUp orders that have student feedback.
/// </summary>
public static class MenuItemRatingAggregator
{
  public static IReadOnlyDictionary<Guid, MenuItemRatingStats> Compute(
    IEnumerable<Order> orders,
    IEnumerable<OrderFeedback> feedbacks)
  {
    var feedbackScoresByOrderId = new Dictionary<Guid, int>();
    foreach (var feedback in feedbacks)
    {
      feedbackScoresByOrderId[feedback.OrderId] = feedback.Score;
    }

    if (feedbackScoresByOrderId.Count == 0)
    {
      return new Dictionary<Guid, MenuItemRatingStats>();
    }

    var totals = new Dictionary<Guid, (long Sum, int Count)>();

    foreach (var order in orders)
    {
      if (order.Status != OrderStatus.PickedUp)
      {
        continue;
      }

      if (!feedbackScoresByOrderId.TryGetValue(order.Id, out var score))
      {
        continue;
      }

      foreach (var menuItemId in order.Lines.Select(l => l.MenuItemId).Distinct())
      {
        var current = totals.GetValueOrDefault(menuItemId);
        totals[menuItemId] = (current.Sum + score, current.Count + 1);
      }
    }

    var result = new Dictionary<Guid, MenuItemRatingStats>(totals.Count);
    foreach (var (menuItemId, (sum, count)) in totals)
    {
      var average = Math.Round((double)sum / count, 1, MidpointRounding.AwayFromZero);
      result[menuItemId] = new MenuItemRatingStats(average, count);
    }

    return result;
  }
}

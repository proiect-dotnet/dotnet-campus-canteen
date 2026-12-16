using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.Feedback;

/// <summary>
/// Turns order feedback into per-dish rating insights.
///
/// Attribution rule (the same one <c>MenuItemRatingAggregator</c> already uses): feedback belongs to an
/// ORDER, so its score is given to every DISTINCT dish of that PickedUp order. A dish ordered twice in
/// one order still gets the score once. Limitation: when one dish of a multi-dish order was bad, the
/// other dishes of that order get the same low score.
/// </summary>
public static class MenuItemRatingInsights
{
  /// <summary>Applies the attribution rule. Feedback of orders that are missing or not PickedUp is ignored.</summary>
  public static IReadOnlyList<DishRating> Attribute(IEnumerable<Order> orders, IEnumerable<OrderFeedback> feedbacks)
  {
    var ordersById = new Dictionary<Guid, Order>();
    foreach (var order in orders)
    {
      if (order.Status == OrderStatus.PickedUp)
      {
        ordersById[order.Id] = order;
      }
    }

    var ratings = new List<DishRating>();
    foreach (var feedback in feedbacks)
    {
      if (!ordersById.TryGetValue(feedback.OrderId, out var order))
      {
        continue;
      }

      foreach (var menuItemId in order.Lines.Select(l => l.MenuItemId).Distinct())
      {
        ratings.Add(new DishRating(menuItemId, feedback.Score, feedback.CreatedAt, feedback.Comment));
      }
    }

    return ratings;
  }

  /// <summary>
  /// Bayesian average: (priorWeight * priorMean + sum of scores) / (priorWeight + count).
  /// With few ratings the result stays close to the prior, so one rating cannot push a dish to 1 or 5.
  /// </summary>
  public static double Smooth(double sum, int count, FeedbackInsightsSettings settings)
  {
    var denominator = settings.PriorWeight + count;
    return denominator <= 0 ? settings.PriorMean : (settings.PriorWeight * settings.PriorMean + sum) / denominator;
  }

  /// <summary>Builds the insight of every dish that has at least one rating. <paramref name="now"/> is a UTC instant.</summary>
  public static IReadOnlyDictionary<Guid, MenuItemRatingInsight> Calculate(
    IEnumerable<DishRating> ratings,
    FeedbackInsightsSettings settings,
    DateTimeOffset now)
  {
    var effective = settings.Normalize();
    return ratings
      .GroupBy(r => r.MenuItemId)
      .ToDictionary(g => g.Key, g => Build(g.Key, g.ToList(), effective, now));
  }

  private static MenuItemRatingInsight Build(Guid menuItemId, IReadOnlyList<DishRating> ratings, FeedbackInsightsSettings settings, DateTimeOffset now)
  {
    var count = ratings.Count;
    var enough = count >= settings.MinRatings;
    double? smoothed = enough
      ? Math.Round(Smooth(ratings.Sum(r => r.Score), count, settings), 2, MidpointRounding.AwayFromZero)
      : null;

    var distribution = new int[RatingScale.Max - RatingScale.Min + 1];
    foreach (var rating in ratings)
    {
      distribution[Math.Clamp(rating.Score, RatingScale.Min, RatingScale.Max) - RatingScale.Min]++;
    }

    var comments = ratings
      .Where(r => !string.IsNullOrWhiteSpace(r.Comment))
      .OrderByDescending(r => r.CreatedAt)
      .Take(settings.CommentsPerItem)
      .Select(r => new AnonymousComment(r.Score, r.Comment!, r.CreatedAt))
      .ToList();

    return new MenuItemRatingInsight(menuItemId, count, smoothed, enough, distribution, Trend(ratings, settings, now), comments);
  }

  // Recent window: (now - N days, now]. Previous window: (now - 2N days, now - N days]. Both are UTC instants,
  // so the local time zone never shifts a rating from one window to the other.
  private static RatingTrend? Trend(IReadOnlyList<DishRating> ratings, FeedbackInsightsSettings settings, DateTimeOffset now)
  {
    var window = TimeSpan.FromDays(settings.TrendWindowDays);
    var recentStart = now - window;
    var previousStart = recentStart - window;

    var recent = ratings.Where(r => r.CreatedAt > recentStart && r.CreatedAt <= now).ToList();
    var previous = ratings.Where(r => r.CreatedAt > previousStart && r.CreatedAt <= recentStart).ToList();
    if (recent.Count < settings.TrendMinRatings || previous.Count < settings.TrendMinRatings)
    {
      return null;
    }

    var recentAverage = recent.Average(r => r.Score);
    var previousAverage = previous.Average(r => r.Score);
    var delta = recentAverage - previousAverage;

    // A tiny epsilon keeps a delta that is exactly the threshold (e.g. 0.3) from being lost to floating point.
    var direction = Math.Abs(delta) + 1e-9 < settings.TrendMinDelta
      ? RatingTrendDirection.Stable
      : delta > 0 ? RatingTrendDirection.Up : RatingTrendDirection.Down;

    return new RatingTrend(
      Math.Round(recentAverage, 2, MidpointRounding.AwayFromZero),
      recent.Count,
      Math.Round(previousAverage, 2, MidpointRounding.AwayFromZero),
      previous.Count,
      direction);
  }
}

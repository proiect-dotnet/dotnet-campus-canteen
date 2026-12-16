namespace dotnet_campus_canteen.Domain.Feedback;

/// <summary>One order score attributed to one dish of that order.</summary>
public sealed record DishRating(Guid MenuItemId, int Score, DateTimeOffset CreatedAt, string? Comment);

public enum RatingTrendDirection
{
  Stable,
  Up,
  Down
}

/// <summary>Average of the last window against the window before it. Only built when both have enough ratings.</summary>
public sealed record RatingTrend(
  double RecentAverage,
  int RecentCount,
  double PreviousAverage,
  int PreviousCount,
  RatingTrendDirection Direction);

/// <summary>A comment without any information about who wrote it.</summary>
public sealed record AnonymousComment(int Score, string Comment, DateTimeOffset CreatedAt);

/// <summary>
/// Aggregated ratings of one dish. <see cref="SmoothedRating"/> is null when the dish has fewer than
/// the minimum number of ratings: the UI then says "too few ratings" instead of showing a score.
/// </summary>
public sealed record MenuItemRatingInsight(
  Guid MenuItemId,
  int RatingCount,
  double? SmoothedRating,
  bool EnoughRatings,
  IReadOnlyList<int> Distribution,
  RatingTrend? Trend,
  IReadOnlyList<AnonymousComment> RecentComments);

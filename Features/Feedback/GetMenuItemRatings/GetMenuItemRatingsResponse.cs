using dotnet_campus_canteen.Domain.Feedback;

namespace dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;

/// <summary>
/// Per-dish ratings for the kitchen. Contains no student id or name: comments are anonymous.
/// Distribution[0] is the number of 1-star ratings, Distribution[4] the number of 5-star ratings.
/// </summary>
public record GetMenuItemRatingsResponse(
  int MinRatings,
  double PriorMean,
  int TrendWindowDays,
  int TotalRatings,
  IReadOnlyList<MenuItemRatingDto> Items);

public record MenuItemRatingDto(
  Guid MenuItemId,
  string Name,
  int RatingCount,
  double? SmoothedRating,
  bool EnoughRatings,
  IReadOnlyList<int> Distribution,
  RatingTrendDto? Trend,
  IReadOnlyList<RatingCommentDto> RecentComments);

/// <summary>Direction is sent as a number: 0 Stable, 1 Up, 2 Down.</summary>
public record RatingTrendDto(
  double RecentAverage,
  int RecentCount,
  double PreviousAverage,
  int PreviousCount,
  RatingTrendDirection Direction);

public record RatingCommentDto(int Score, string Comment, DateTimeOffset CreatedAt);

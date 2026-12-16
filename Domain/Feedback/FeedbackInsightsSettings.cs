namespace dotnet_campus_canteen.Domain.Feedback;

/// <summary>
/// Tuning values for the per-dish rating insights. Every value is clamped to a safe range;
/// an out-of-range configuration falls back to the default instead of failing.
/// </summary>
public sealed record FeedbackInsightsSettings
{
  public const int DefaultMinRatings = 5;
  public const double DefaultPriorMean = 3.5;
  public const double DefaultPriorWeight = 5;
  public const int DefaultTrendWindowDays = 14;
  public const int DefaultTrendMinRatings = 3;
  public const double DefaultTrendMinDelta = 0.3;
  public const double DefaultSuggestionWeight = 0.2;
  public const int DefaultCommentsPerItem = 3;
  public const int MaxCommentsPerItem = 10;

  public static FeedbackInsightsSettings Default { get; } = new();

  /// <summary>Below this many ratings a dish shows "too few ratings" instead of a score (1-100).</summary>
  public int MinRatings { get; init; } = DefaultMinRatings;

  /// <summary>Score every dish starts from before its own ratings count (1-5).</summary>
  public double PriorMean { get; init; } = DefaultPriorMean;

  /// <summary>How many "virtual" ratings the prior is worth (0-100). 0 means the plain average.</summary>
  public double PriorWeight { get; init; } = DefaultPriorWeight;

  /// <summary>Length of each of the two periods compared by the trend, in days (1-90).</summary>
  public int TrendWindowDays { get; init; } = DefaultTrendWindowDays;

  /// <summary>Ratings needed in EACH period before a trend is shown (1-100).</summary>
  public int TrendMinRatings { get; init; } = DefaultTrendMinRatings;

  /// <summary>Smallest change of the average that counts as up or down (0-4).</summary>
  public double TrendMinDelta { get; init; } = DefaultTrendMinDelta;

  /// <summary>How much the rating can move a dish in the menu suggestion (0-1). 0 turns it off.</summary>
  public double SuggestionWeight { get; init; } = DefaultSuggestionWeight;

  /// <summary>How many recent comments are returned per dish (0-10).</summary>
  public int CommentsPerItem { get; init; } = DefaultCommentsPerItem;

  /// <summary>Returns a copy where every out-of-range value is replaced by its default.</summary>
  public FeedbackInsightsSettings Normalize() => new()
  {
    MinRatings = MinRatings is >= 1 and <= 100 ? MinRatings : DefaultMinRatings,
    PriorMean = PriorMean is >= RatingScale.Min and <= RatingScale.Max ? PriorMean : DefaultPriorMean,
    PriorWeight = PriorWeight is >= 0 and <= 100 ? PriorWeight : DefaultPriorWeight,
    TrendWindowDays = TrendWindowDays is >= 1 and <= 90 ? TrendWindowDays : DefaultTrendWindowDays,
    TrendMinRatings = TrendMinRatings is >= 1 and <= 100 ? TrendMinRatings : DefaultTrendMinRatings,
    TrendMinDelta = TrendMinDelta is >= 0 and <= 4 ? TrendMinDelta : DefaultTrendMinDelta,
    SuggestionWeight = SuggestionWeight is >= 0 and <= 1 ? SuggestionWeight : DefaultSuggestionWeight,
    CommentsPerItem = CommentsPerItem is >= 0 and <= MaxCommentsPerItem ? CommentsPerItem : DefaultCommentsPerItem,
  };
}

/// <summary>The 1-5 scale of <c>OrderFeedback.Score</c>.</summary>
public static class RatingScale
{
  public const int Min = 1;
  public const int Max = 5;
}

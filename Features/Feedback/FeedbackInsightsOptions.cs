using dotnet_campus_canteen.Domain.Feedback;

namespace dotnet_campus_canteen.Features.Feedback;

/// <summary>Configuration section "FeedbackInsights". Out-of-range values fall back to the defaults.</summary>
public class FeedbackInsightsOptions
{
  public const string SectionName = "FeedbackInsights";

  public int MinRatings { get; set; } = FeedbackInsightsSettings.DefaultMinRatings;
  public double PriorMean { get; set; } = FeedbackInsightsSettings.DefaultPriorMean;
  public double PriorWeight { get; set; } = FeedbackInsightsSettings.DefaultPriorWeight;
  public int TrendWindowDays { get; set; } = FeedbackInsightsSettings.DefaultTrendWindowDays;
  public int TrendMinRatings { get; set; } = FeedbackInsightsSettings.DefaultTrendMinRatings;
  public double TrendMinDelta { get; set; } = FeedbackInsightsSettings.DefaultTrendMinDelta;
  public double SuggestionWeight { get; set; } = FeedbackInsightsSettings.DefaultSuggestionWeight;
  public int CommentsPerItem { get; set; } = FeedbackInsightsSettings.DefaultCommentsPerItem;

  public FeedbackInsightsSettings ToSettings() => new FeedbackInsightsSettings
  {
    MinRatings = MinRatings,
    PriorMean = PriorMean,
    PriorWeight = PriorWeight,
    TrendWindowDays = TrendWindowDays,
    TrendMinRatings = TrendMinRatings,
    TrendMinDelta = TrendMinDelta,
    SuggestionWeight = SuggestionWeight,
    CommentsPerItem = CommentsPerItem,
  }.Normalize();
}

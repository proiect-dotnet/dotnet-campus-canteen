using System.Globalization;
using dotnet_campus_canteen.Domain.Feedback;

namespace dotnet_campus_canteen.Domain.MenuSuggestions;

/// <summary>
/// How much the student rating moves a dish in the menu suggestion. Only dishes with enough ratings get one;
/// a dish without an adjustment is ranked exactly as before (factor 1).
/// </summary>
public sealed record MenuItemRatingAdjustment(double Rating, double Factor)
{
  /// <summary>
  /// factor = 1 + weight * (rating - priorMean) / (5 - 1). With the default weight 0.2 and prior 3.5 the factor
  /// stays between 0.875 (rating 1) and 1.075 (rating 5), so the rating can only reorder dishes whose predicted demand is close.
  /// </summary>
  public static MenuItemRatingAdjustment From(double rating, FeedbackInsightsSettings settings)
  {
    var effective = settings.Normalize();
    var factor = 1 + effective.SuggestionWeight * (rating - effective.PriorMean) / (RatingScale.Max - RatingScale.Min);
    return new MenuItemRatingAdjustment(rating, factor);
  }

  /// <summary>Builds the adjustments from the insights: only dishes above the minimum number of ratings.</summary>
  public static IReadOnlyDictionary<Guid, MenuItemRatingAdjustment> FromInsights(
    IReadOnlyDictionary<Guid, MenuItemRatingInsight> insights,
    FeedbackInsightsSettings settings)
  {
    if (settings.Normalize().SuggestionWeight <= 0)
    {
      return new Dictionary<Guid, MenuItemRatingAdjustment>();
    }

    return insights.Values
      .Where(i => i.EnoughRatings && i.SmoothedRating is not null)
      .ToDictionary(i => i.MenuItemId, i => From(i.SmoothedRating!.Value, settings));
  }

  internal string Describe(bool movedUp) =>
    string.Create(CultureInfo.InvariantCulture, $"student rating {Rating:0.0}/5, moved {(movedUp ? "up" : "down")}");
}

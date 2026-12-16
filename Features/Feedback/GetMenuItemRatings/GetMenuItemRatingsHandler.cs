using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Feedback;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;

/// <summary>
/// Read-only per-dish rating summary for the kitchen and the admin. Every dish of the catalog is listed,
/// even without ratings, so the kitchen sees which dishes have too few ratings.
/// Order: dishes with enough ratings by smoothed score (best first), then the others by number of ratings.
/// </summary>
public class GetMenuItemRatingsHandler : IQueryHandler<GetMenuItemRatingsQuery, GetMenuItemRatingsResponse>
{
  private readonly IMenuItemRatingService _ratingService;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly ILogger<GetMenuItemRatingsHandler> _logger;

  public GetMenuItemRatingsHandler(
    IMenuItemRatingService ratingService,
    IMenuItemRepository menuItemRepo,
    ILogger<GetMenuItemRatingsHandler> logger)
  {
    _ratingService = ratingService;
    _menuItemRepo = menuItemRepo;
    _logger = logger;
  }

  public async Task<Result<GetMenuItemRatingsResponse>> HandleAsync(GetMenuItemRatingsQuery query)
  {
    var settings = _ratingService.Settings;
    var comments = query.Comments ?? settings.CommentsPerItem;
    if (comments < 0 || comments > FeedbackInsightsSettings.MaxCommentsPerItem)
    {
      var error = new Error(
        "InvalidCommentsLimit",
        $"Comments per dish must be between 0 and {FeedbackInsightsSettings.MaxCommentsPerItem} | Provided Comments: {comments}");
      _logger.LogWarning("Invalid comments limit {Comments}: {Message}", comments, error.Message);
      return Result.Failure<GetMenuItemRatingsResponse>(error);
    }

    _logger.LogInformation("Building per-dish rating summary with {Comments} comments per dish", comments);
    var insights = await _ratingService.GetInsightsAsync(comments);
    var menuItems = await _menuItemRepo.GetAllAsync();

    var items = menuItems
      .Select(item => ToDto(item, insights.GetValueOrDefault(item.Id)))
      .OrderByDescending(i => i.EnoughRatings)
      .ThenByDescending(i => i.SmoothedRating ?? 0)
      .ThenByDescending(i => i.RatingCount)
      .ThenBy(i => i.Name, StringComparer.Ordinal)
      .ToList();

    return Result.Success(new GetMenuItemRatingsResponse(
      settings.MinRatings,
      settings.PriorMean,
      settings.TrendWindowDays,
      items.Sum(i => i.RatingCount),
      items));
  }

  private static MenuItemRatingDto ToDto(MenuItem item, MenuItemRatingInsight? insight)
  {
    if (insight is null)
    {
      return new MenuItemRatingDto(item.Id, item.Name, 0, null, false, [0, 0, 0, 0, 0], null, []);
    }

    var trend = insight.Trend is { } t
      ? new RatingTrendDto(t.RecentAverage, t.RecentCount, t.PreviousAverage, t.PreviousCount, t.Direction)
      : null;

    return new MenuItemRatingDto(
      item.Id,
      item.Name,
      insight.RatingCount,
      insight.SmoothedRating is double rating ? Math.Round(rating, 1, MidpointRounding.AwayFromZero) : null,
      insight.EnoughRatings,
      insight.Distribution,
      trend,
      insight.RecentComments.Select(c => new RatingCommentDto(c.Score, c.Comment, c.CreatedAt)).ToList());
  }
}

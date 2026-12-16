using dotnet_campus_canteen.Domain.Feedback;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Feedback;

/// <summary>Loads the feedback once and builds the per-dish rating insights. Read-only.</summary>
public interface IMenuItemRatingService
{
  FeedbackInsightsSettings Settings { get; }

  Task<IReadOnlyDictionary<Guid, MenuItemRatingInsight>> GetInsightsAsync(int? commentsPerItem = null);

  /// <summary>
  /// Fills the optional SmoothedRating / EnoughRatings fields of menu item responses. Every other field,
  /// including the existing AverageRating and RatingCount, is copied unchanged.
  /// </summary>
  Task<IReadOnlyList<GetMenuItemsResponse>> AddRatingsAsync(IReadOnlyList<GetMenuItemsResponse> items);
}

public class MenuItemRatingService : IMenuItemRatingService
{
  private readonly IOrderFeedbackRepository _feedbackRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly TimeProvider _timeProvider;

  public MenuItemRatingService(
    IOrderFeedbackRepository feedbackRepo,
    IOrderRepository orderRepo,
    TimeProvider timeProvider,
    IOptions<FeedbackInsightsOptions> options)
  {
    _feedbackRepo = feedbackRepo;
    _orderRepo = orderRepo;
    _timeProvider = timeProvider;
    Settings = options.Value.ToSettings();
  }

  public FeedbackInsightsSettings Settings { get; }

  public async Task<IReadOnlyDictionary<Guid, MenuItemRatingInsight>> GetInsightsAsync(int? commentsPerItem = null)
  {
    var feedbacks = await _feedbackRepo.GetAllAsync();
    if (feedbacks.Count == 0)
    {
      return new Dictionary<Guid, MenuItemRatingInsight>();
    }

    var pickedUp = await _orderRepo.GetByStatusesAsync([OrderStatus.PickedUp]);
    var settings = commentsPerItem is null ? Settings : Settings with { CommentsPerItem = commentsPerItem.Value };
    return MenuItemRatingInsights.Calculate(
      MenuItemRatingInsights.Attribute(pickedUp, feedbacks),
      settings,
      _timeProvider.GetUtcNow());
  }

  public async Task<IReadOnlyList<GetMenuItemsResponse>> AddRatingsAsync(IReadOnlyList<GetMenuItemsResponse> items)
  {
    if (items.Count == 0)
    {
      return items;
    }

    var insights = await GetInsightsAsync(commentsPerItem: 0);
    return items
      .Select(item =>
      {
        var insight = insights.GetValueOrDefault(item.Id);
        return item with
        {
          SmoothedRating = insight?.SmoothedRating is double rating ? Math.Round(rating, 1, MidpointRounding.AwayFromZero) : null,
          EnoughRatings = insight?.EnoughRatings ?? false,
        };
      })
      .ToList();
  }
}

using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Feedback;
using dotnet_campus_canteen.Features.Orders;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsHandler : IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>>
{
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<GetMenuItemsHandler> _logger;
  private readonly IOrderRepository? _orderRepo;
  private readonly IOrderFeedbackRepository? _feedbackRepo;
  private readonly IMenuItemRatingService? _ratingService;

  public GetMenuItemsHandler(
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      ILogger<GetMenuItemsHandler> logger,
      IOrderRepository? orderRepo = null,
      IOrderFeedbackRepository? feedbackRepo = null,
      IMenuItemRatingService? ratingService = null)
  {
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
    _orderRepo = orderRepo;
    _feedbackRepo = feedbackRepo;
    _ratingService = ratingService;
  }

  public async Task<Result<IReadOnlyList<GetMenuItemsResponse>>> HandleAsync(GetMenuItemsQuery query)
  {
    _logger.LogInformation("Fetching all MenuItems");

    string? normalizedTag = null;
    if (!string.IsNullOrWhiteSpace(query.DietaryTag))
    {
      var tagResult = DietaryTags.NormalizeAndValidate([query.DietaryTag]);
      if (tagResult.IsFailure)
      {
        return Result.Failure<IReadOnlyList<GetMenuItemsResponse>>(tagResult.Error!);
      }
      normalizedTag = tagResult.Value.First();
    }

    var items = await _menuItemRepo.GetAllAsync();
    if (query.OnlyAvailable == true)
    {
      var stocks = await _stockRepo.GetAllStocksAsync();
      items = items.Where(item => item.IngredientCounts.All(pair => stocks.TryGetValue(pair.Key, out var q) && q >= pair.Value)).ToList();
    }

    if (query.ExcludeAllergens is { Count: > 0 })
    {
      var excluded = query.ExcludeAllergens.ToHashSet();
      items = items.Where(item => !item.GetAllergens().Any(excluded.Contains)).ToList();
    }

    if (normalizedTag is not null)
    {
      items = items
        .Where(item => item.DietaryTags.Contains(normalizedTag, StringComparer.OrdinalIgnoreCase))
        .ToList();
    }

    IReadOnlyDictionary<Guid, MenuItemRatingStats> ratings = new Dictionary<Guid, MenuItemRatingStats>();
    if (_orderRepo is not null && _feedbackRepo is not null && items.Count > 0)
    {
      var feedbacks = await _feedbackRepo.GetAllAsync();
      if (feedbacks.Count > 0)
      {
        var pickedUpOrders = await _orderRepo.GetByStatusesAsync([OrderStatus.PickedUp]);
        ratings = MenuItemRatingAggregator.Compute(pickedUpOrders, feedbacks);
      }
    }

    IReadOnlyList<GetMenuItemsResponse> response = items
      .Select(item => MapToResponse(item, ratings.GetValueOrDefault(item.Id)))
      .ToList();
    if (_ratingService is not null)
    {
      response = await _ratingService.AddRatingsAsync(response);
    }

    return Result.Success(response);
  }

  internal static GetMenuItemsResponse MapToResponse(MenuItem item, MenuItemRatingStats stats = default)
  {
    return new GetMenuItemsResponse(
      item.Id,
      item.Price.Value,
      item.Price.Currency,
      item.Name,
      item.ImgUrl,
      item.Description,
      item.Ingredients,
      item.IngredientCounts,
      item.GetAllergens(),
      item.CustomAllergens,
      item.DietaryTags,
      stats.AverageRating,
      stats.RatingCount);
  }
}

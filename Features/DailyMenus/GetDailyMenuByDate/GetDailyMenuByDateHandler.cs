using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Feedback;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.Orders;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;

public class GetDailyMenuByDateHandler : IQueryHandler<GetDailyMenuByDateQuery, GetDailyMenuByDateResponse>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<GetDailyMenuByDateHandler> _logger;
  private readonly IMenuItemRepository? _menuItemRepo;
  private readonly IOrderRepository? _orderRepo;
  private readonly IOrderFeedbackRepository? _feedbackRepo;
  private readonly IMenuItemRatingService? _ratingService;

  public GetDailyMenuByDateHandler(
    IDailyMenuRepository repo,
    ILogger<GetDailyMenuByDateHandler> logger,
    IMenuItemRepository? menuItemRepo = null,
    IOrderRepository? orderRepo = null,
    IOrderFeedbackRepository? feedbackRepo = null,
    IMenuItemRatingService? ratingService = null)
  {
    _repo = repo;
    _logger = logger;
    _menuItemRepo = menuItemRepo;
    _orderRepo = orderRepo;
    _feedbackRepo = feedbackRepo;
    _ratingService = ratingService;
  }

  public async Task<Result<GetDailyMenuByDateResponse>> HandleAsync(GetDailyMenuByDateQuery query)
  {
    _logger.LogInformation("Fetching DailyMenu for date {Date}", query.Date);
    var menu = await _repo.GetByDateAsync(query.Date);
    if (menu is null)
    {
      var error = new Error("DailyMenuNotFound", $"DailyMenu for date {query.Date} was not found");
      _logger.LogWarning("DailyMenu for date {Date} not found: {Message}", query.Date, error.Message);
      return Result.Failure<GetDailyMenuByDateResponse>(error);
    }

    IReadOnlyList<GetMenuItemsResponse>? enrichedItems = null;
    if (_menuItemRepo is not null)
    {
      if (menu.MenuItemIds.Count == 0)
      {
        enrichedItems = [];
      }
      else
      {
        var menuItems = await _menuItemRepo.GetByIdsAsync(menu.MenuItemIds);
        var byId = menuItems.ToDictionary(m => m.Id);

        IReadOnlyDictionary<Guid, MenuItemRatingStats> ratings = new Dictionary<Guid, MenuItemRatingStats>();
        if (_orderRepo is not null && _feedbackRepo is not null)
        {
          var feedbacks = await _feedbackRepo.GetAllAsync();
          if (feedbacks.Count > 0)
          {
            var pickedUpOrders = await _orderRepo.GetByStatusesAsync([OrderStatus.PickedUp]);
            ratings = MenuItemRatingAggregator.Compute(pickedUpOrders, feedbacks);
          }
        }

        enrichedItems = menu.MenuItemIds
          .Where(byId.ContainsKey)
          .Select(id => GetMenuItemsHandler.MapToResponse(byId[id], ratings.GetValueOrDefault(id)))
          .ToList()
          .AsReadOnly();
        if (_ratingService is not null)
        {
          enrichedItems = await _ratingService.AddRatingsAsync(enrichedItems);
        }
      }
    }

    var response = new GetDailyMenuByDateResponse(menu.Id, menu.MenuDate, menu.MenuItemIds, enrichedItems);
    return Result.Success(response);
  }
}

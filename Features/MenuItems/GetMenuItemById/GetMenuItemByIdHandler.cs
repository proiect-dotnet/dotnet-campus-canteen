using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public class GetMenuItemByIdHandler : IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<GetMenuItemByIdHandler> _logger;
  private readonly IOrderRepository? _orderRepo;
  private readonly IOrderFeedbackRepository? _feedbackRepo;

  public GetMenuItemByIdHandler(
      IMenuItemRepository repo,
      ILogger<GetMenuItemByIdHandler> logger,
      IOrderRepository? orderRepo = null,
      IOrderFeedbackRepository? feedbackRepo = null)
  {
    _repo = repo;
    _logger = logger;
    _orderRepo = orderRepo;
    _feedbackRepo = feedbackRepo;
  }

  public async Task<Result<GetMenuItemByIdResponse>> HandleAsync(GetMenuItemByIdQuery query)
  {
    _logger.LogInformation("Fetching MenuItem with ID {Id}", query.Id);
    var item = await _repo.GetByIdAsync(query.Id);
    if (item is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {query.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetMenuItemByIdResponse>(error);
    }

    MenuItemRatingStats stats = default;
    if (_orderRepo is not null && _feedbackRepo is not null)
    {
      var feedbacks = await _feedbackRepo.GetAllAsync();
      if (feedbacks.Count > 0)
      {
        var pickedUpOrders = await _orderRepo.GetByStatusesAsync([OrderStatus.PickedUp]);
        stats = MenuItemRatingAggregator.Compute(pickedUpOrders, feedbacks).GetValueOrDefault(item.Id);
      }
    }

    var response = new GetMenuItemByIdResponse(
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
    return Result.Success(response);
  }
}

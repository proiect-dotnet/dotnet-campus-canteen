using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.PickupRecommendations;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;

/// <summary>
/// Shows the load of every pickup window of a day and recommends the quietest one in which the
/// cart can realistically be ready. Window capacities come from the existing
/// <see cref="PickupWindowAvailabilityService"/> with the existing PickupWindow:MaxOrdersPerWindow
/// setting; the preparation time comes from the existing <see cref="IReadyTimeEstimator"/>.
/// Pickup windows are wall-clock (local) times, like in the web client.
/// </summary>
public class GetPickupRecommendationHandler : IQueryHandler<GetPickupRecommendationQuery, GetPickupRecommendationResponse>
{
  public const int MaxCartPortions = 50;

  private readonly IOrderRepository _orderRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IReadyTimeEstimator _estimator;
  private readonly ICanteenClock _clock;
  private readonly int _maxOrdersPerWindow;
  private readonly ILogger<GetPickupRecommendationHandler> _logger;

  public GetPickupRecommendationHandler(
      IOrderRepository orderRepo,
      IMenuItemRepository menuItemRepo,
      IReadyTimeEstimator estimator,
      TimeProvider timeProvider,
      ILogger<GetPickupRecommendationHandler> logger,
      IOptionsSnapshot<PickupWindowOptions>? options = null,
      ICanteenClock? clock = null)
  {
    _orderRepo = orderRepo;
    _menuItemRepo = menuItemRepo;
    _estimator = estimator;
    _clock = clock ?? dotnet_campus_canteen.Infrastructure.Time.CanteenClock.Default(timeProvider);
    _logger = logger;
    _maxOrdersPerWindow = options?.Value?.GetEffectiveMaxOrdersPerWindow()
        ?? PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;
  }

  public async Task<Result<GetPickupRecommendationResponse>> HandleAsync(GetPickupRecommendationQuery query)
  {
    _logger.LogInformation("Recommending a pickup window for {Date} ({Portions} portions)", query.Date, query.MenuItemIds.Count);

    if (query.MenuItemIds.Count > MaxCartPortions)
    {
      var error = new Error("InvalidRecommendationRequest", $"A recommendation can be computed for at most {MaxCartPortions} portions | Provided: {query.MenuItemIds.Count}");
      _logger.LogWarning("Invalid pickup recommendation request: {Message}", error.Message);
      return Result.Failure<GetPickupRecommendationResponse>(error);
    }

    var distinctIds = query.MenuItemIds.Distinct().ToList();
    var menuItems = distinctIds.Count > 0
        ? (await _menuItemRepo.GetByIdsAsync(distinctIds)).ToDictionary(m => m.Id)
        : [];
    var missingId = distinctIds.FirstOrDefault(id => !menuItems.ContainsKey(id));
    if (missingId != Guid.Empty)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {missingId} was not found");
      _logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", missingId, error.Message);
      return Result.Failure<GetPickupRecommendationResponse>(error);
    }

    var dayStart = query.Date.ToDateTime(TimeOnly.MinValue);
    var dayOrders = await _orderRepo.GetActiveByPickupDateRangeAsync(dayStart, dayStart.AddDays(1));
    var capacities = PickupWindowAvailabilityService.GetDailyWindowCapacities(query.Date, dayOrders, _maxOrdersPerWindow);

    // Same queue definition as ConfirmOrderHandler: orders currently being cooked.
    var queue = await _orderRepo.GetByStatusesAsync([OrderStatus.Cooking, OrderStatus.AlmostReady]);
    var localNow = _clock.Now();
    var input = query.MenuItemIds.Count == 0
        ? new ReadyTimeInput(1, 0, queue.Count, localNow.Hour)
        : new ReadyTimeInput(query.MenuItemIds.Count, query.MenuItemIds.Sum(id => menuItems[id].Ingredients.Count), queue.Count, localNow.Hour);
    var estimate = _estimator.Estimate(input);

    // Conservative: use the upper end of the estimate.
    var now = localNow.DateTime;
    var earliestReadyAt = now.AddMinutes(estimate.ToMinutes);
    var recommendation = PickupWindowRecommender.Recommend(capacities, now, earliestReadyAt);

    var response = new GetPickupRecommendationResponse(
      query.Date,
      estimate.ToMinutes,
      earliestReadyAt,
      recommendation.Windows.Select(ToDto).ToList().AsReadOnly(),
      recommendation.Recommended is null ? null : ToDto(recommendation.Recommended),
      recommendation.Reason);

    _logger.LogInformation("Pickup recommendation for {Date}: {Reason}", query.Date, recommendation.Reason);
    return Result.Success(response);
  }

  private static PickupWindowLoadDto ToDto(PickupWindowLoad load) =>
    new(
      load.WindowStart,
      load.WindowEnd,
      load.BookedCount,
      load.MaxCapacity,
      load.RemainingSpots,
      load.LoadPercent,
      load.IsFull,
      load.IsAvailable,
      load.UnavailableReason?.ToString(),
      load.IsRecommended);
}

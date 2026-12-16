using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.DailyMenus.GetPickupWindows;

public class GetPickupWindowsHandler : IQueryHandler<GetPickupWindowsQuery, IReadOnlyList<PickupWindowCapacityDto>>
{
  private readonly IOrderRepository _orderRepo;
  private readonly int _maxOrdersPerWindow;
  private readonly ILogger<GetPickupWindowsHandler> _logger;

  public GetPickupWindowsHandler(
      IOrderRepository orderRepo,
      ILogger<GetPickupWindowsHandler> logger,
      IOptionsSnapshot<PickupWindowOptions>? options = null)
  {
    _orderRepo = orderRepo;
    _logger = logger;
    _maxOrdersPerWindow = options?.Value?.GetEffectiveMaxOrdersPerWindow()
        ?? PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;
  }

  public async Task<Result<IReadOnlyList<PickupWindowCapacityDto>>> HandleAsync(GetPickupWindowsQuery query)
  {
    _logger.LogInformation("Fetching pickup window capacities for {Date}", query.Date);

    var orders = await _orderRepo.GetAllAsync();
    var capacities = PickupWindowAvailabilityService.GetDailyWindowCapacities(
        query.Date,
        orders,
        _maxOrdersPerWindow);

    var response = capacities
        .Select(c => new PickupWindowCapacityDto(
            c.WindowStart,
            c.WindowEnd,
            c.BookedCount,
            c.MaxCapacity,
            c.RemainingSpots,
            c.IsFull))
        .ToList()
        .AsReadOnly();

    return Result.Success<IReadOnlyList<PickupWindowCapacityDto>>(response);
  }
}

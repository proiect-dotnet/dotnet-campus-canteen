using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.GetOrderStatus;

public class GetOrderStatusHandler : IQueryHandler<GetOrderStatusQuery, GetOrderStatusResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<GetOrderStatusHandler> _logger;

  public GetOrderStatusHandler(IOrderRepository repo, ILogger<GetOrderStatusHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetOrderStatusResponse>> HandleAsync(GetOrderStatusQuery query)
  {
    _logger.LogInformation("Fetching Order status with ID {Id}", query.Id);
    var order = await _repo.GetByIdAsync(query.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {query.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetOrderStatusResponse>(error);
    }

    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var response = new GetOrderStatusResponse(
        order.Id,
        order.Status,
        pickupDto,
        order.EstimatedReadyFrom,
        order.EstimatedReadyTo);

    return Result.Success(response);
  }
}

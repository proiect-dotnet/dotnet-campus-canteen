using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;

public class GetOrderReadyTimeHandler : IQueryHandler<GetOrderReadyTimeQuery, GetOrderReadyTimeResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<GetOrderReadyTimeHandler> _logger;

  public GetOrderReadyTimeHandler(IOrderRepository repo, ILogger<GetOrderReadyTimeHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetOrderReadyTimeResponse>> HandleAsync(GetOrderReadyTimeQuery query)
  {
    _logger.LogInformation("Fetching ready time for Order with ID {Id}", query.Id);
    var order = await _repo.GetByIdAsync(query.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {query.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetOrderReadyTimeResponse>(error);
    }

    return Result.Success(new GetOrderReadyTimeResponse(order.Id, order.Status, order.ConfirmedAt, order.EstimatedReadyFrom, order.EstimatedReadyTo));
  }
}

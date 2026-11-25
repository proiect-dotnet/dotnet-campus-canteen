using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.GetOrders;

public class GetOrdersHandler : IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<GetOrdersHandler> _logger;

  public GetOrdersHandler(IOrderRepository repo, ILogger<GetOrdersHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetOrdersResponse>>> HandleAsync(GetOrdersQuery query)
  {
    _logger.LogInformation("Fetching Orders, filter studentId: {StudentId}", query.StudentId);
    var orders = query.StudentId.HasValue
      ? await _repo.GetByStudentIdAsync(query.StudentId.Value)
      : await _repo.GetAllAsync();

    IReadOnlyList<GetOrdersResponse> response = orders.Select(MapToResponse).ToList();
    return Result.Success(response);
  }

  private static GetOrdersResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new GetOrdersResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}

using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.GetOrderById;

public class GetOrderByIdHandler : IQueryHandler<GetOrderByIdQuery, GetOrderByIdResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<GetOrderByIdHandler> _logger;

  public GetOrderByIdHandler(IOrderRepository repo, ILogger<GetOrderByIdHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<GetOrderByIdResponse>> HandleAsync(GetOrderByIdQuery query)
  {
    _logger.LogInformation("Fetching Order with ID {Id}", query.Id);
    var order = await _repo.GetByIdAsync(query.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {query.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", query.Id, error.Message);
      return Result.Failure<GetOrderByIdResponse>(error);
    }

    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    var response = new GetOrderByIdResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto, order.PaymentMethod);

    _logger.LogInformation("Successfully fetched Order with ID {Id}", query.Id);
    return Result.Success(response);
  }
}

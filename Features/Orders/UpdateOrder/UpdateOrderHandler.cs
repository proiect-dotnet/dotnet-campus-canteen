using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.UpdateOrder;

public class UpdateOrderHandler : ICommandHandler<UpdateOrderCommand, UpdateOrderResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<UpdateOrderHandler> _logger;

  public UpdateOrderHandler(IOrderRepository repo, ILogger<UpdateOrderHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateOrderResponse>> HandleAsync(UpdateOrderCommand command)
  {
    _logger.LogInformation("Updating Order with ID {Id} to Status {Status}", command.Id, command.Status);
    var order = await _repo.GetByIdAsync(command.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateOrderResponse>(error);
    }

    Result transitionResult = command.Status switch
    {
      OrderStatus.Cancelled => order.Cancel(),
      OrderStatus.PickedUp => order.MarkPickedUp(),
      OrderStatus.NoShow => order.MarkNoShow(),
      _ => Result.Failure(new Error("InvalidOrderStatusTransition", $"Invalid order status transition to {command.Status}"))
    };

    if (transitionResult.IsFailure)
    {
      _logger.LogWarning("Invalid order status transition for Order {Id}: {Message}", command.Id, transitionResult.Error!.Message);
      return Result.Failure<UpdateOrderResponse>(transitionResult.Error!);
    }

    var updateResult = await _repo.UpdateAsync(order);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateOrderResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully updated Order with ID {Id}", command.Id);
    return Result.Success(MapToResponse(order));
  }

  private static UpdateOrderResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new UpdateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}

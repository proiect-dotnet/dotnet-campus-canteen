using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.CreateOrder;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;

public class MarkOrderPickedUpHandler : ICommandHandler<MarkOrderPickedUpCommand, MarkOrderPickedUpResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderPickedUpHandler> _logger;
  private readonly TimeProvider _timeProvider;
  private readonly IUnitOfWork? _unitOfWork;

  public MarkOrderPickedUpHandler(
    IOrderRepository repo,
    ILogger<MarkOrderPickedUpHandler> logger,
    TimeProvider timeProvider,
    IUnitOfWork? unitOfWork = null)
  {
    _repo = repo;
    _logger = logger;
    _timeProvider = timeProvider;
    _unitOfWork = unitOfWork;
  }

  public async Task<Result<MarkOrderPickedUpResponse>> HandleAsync(MarkOrderPickedUpCommand command)
  {
    _logger.LogInformation("Marking Order with ID {Id} as PickedUp", command.Id);

    // Pickup is not allowed before 10:00 — the kitchen is still accepting orders until then
    var now = _timeProvider.GetLocalNow();
    if (TimeOnly.FromTimeSpan(now.TimeOfDay) < CreateOrderHandler.OrderCutoff)
    {
      var error = new Error(
        "PickupNotYetAllowed",
        $"Pickup is not allowed before {CreateOrderHandler.OrderCutoff}. Current time: {now:HH:mm}");
      _logger.LogWarning("Cannot mark order as picked up before {Cutoff}: {Message}", CreateOrderHandler.OrderCutoff, error.Message);
      return Result.Failure<MarkOrderPickedUpResponse>(error);
    }

    var order = await _repo.GetByIdAsync(command.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<MarkOrderPickedUpResponse>(error);
    }

    var transitionResult = order.MarkPickedUp();
    if (transitionResult.IsFailure)
    {
      _logger.LogWarning("Invalid order status transition for Order {Id}: {Message}", command.Id, transitionResult.Error!.Message);
      return Result.Failure<MarkOrderPickedUpResponse>(transitionResult.Error!);
    }

    async Task<Result<MarkOrderPickedUpResponse>> PersistAsync()
    {
      var updateResult = await _repo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
        return Result.Failure<MarkOrderPickedUpResponse>(updateResult.Error!);
      }

      return Result.Success(new MarkOrderPickedUpResponse(order.Id, order.Status));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully marked Order with ID {Id} as PickedUp", command.Id);
    return persistenceResult;
  }
}

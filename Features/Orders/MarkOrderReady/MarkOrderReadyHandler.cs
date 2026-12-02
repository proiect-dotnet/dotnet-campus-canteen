using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.Notifications;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderReady;

public class MarkOrderReadyHandler : ICommandHandler<MarkOrderReadyCommand, MarkOrderReadyResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderReadyHandler> _logger;
  private readonly IOrderStatusNotifier _notifier;
  private readonly TimeProvider _timeProvider;

  public MarkOrderReadyHandler(
    IOrderRepository repo,
    ILogger<MarkOrderReadyHandler> logger,
    IOrderStatusNotifier notifier,
    TimeProvider timeProvider)
  {
    _repo = repo;
    _logger = logger;
    _notifier = notifier;
    _timeProvider = timeProvider;
  }

  public async Task<Result<MarkOrderReadyResponse>> HandleAsync(MarkOrderReadyCommand command)
  {
    _logger.LogInformation("Marking Order with ID {Id} as Ready", command.Id);
    var order = await _repo.GetByIdAsync(command.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<MarkOrderReadyResponse>(error);
    }

    var transitionResult = order.MarkReady();
    if (transitionResult.IsFailure)
    {
      _logger.LogWarning("Invalid order status transition for Order {Id}: {Message}", command.Id, transitionResult.Error!.Message);
      return Result.Failure<MarkOrderReadyResponse>(transitionResult.Error!);
    }

    var updateResult = await _repo.UpdateAsync(order);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<MarkOrderReadyResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully marked Order with ID {Id} as Ready", command.Id);
    await _notifier.NotifyStatusChangedSafelyAsync(order, _timeProvider, _logger);
    return Result.Success(new MarkOrderReadyResponse(order.Id, order.Status));
  }
}

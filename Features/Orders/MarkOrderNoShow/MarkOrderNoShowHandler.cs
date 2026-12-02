using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.Notifications;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;

public class MarkOrderNoShowHandler : ICommandHandler<MarkOrderNoShowCommand, MarkOrderNoShowResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderNoShowHandler> _logger;
  private readonly TimeProvider _timeProvider;
  private readonly IOrderStatusNotifier _notifier;

  public MarkOrderNoShowHandler(
      IOrderRepository repo,
      ILogger<MarkOrderNoShowHandler> logger,
      IOrderStatusNotifier notifier,
      TimeProvider? timeProvider = null)
  {
    _repo = repo;
    _logger = logger;
    _notifier = notifier;
    _timeProvider = timeProvider ?? TimeProvider.System;
  }

  public async Task<Result<MarkOrderNoShowResponse>> HandleAsync(MarkOrderNoShowCommand command)
  {
    _logger.LogInformation("Marking Order with ID {Id} as NoShow", command.Id);
    var order = await _repo.GetByIdAsync(command.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<MarkOrderNoShowResponse>(error);
    }

    var transitionResult = order.MarkNoShow(_timeProvider.GetUtcNow());
    if (transitionResult.IsFailure)
    {
      _logger.LogWarning("Invalid order status transition for Order {Id}: {Message}", command.Id, transitionResult.Error!.Message);
      return Result.Failure<MarkOrderNoShowResponse>(transitionResult.Error!);
    }

    var updateResult = await _repo.UpdateAsync(order);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<MarkOrderNoShowResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully marked Order with ID {Id} as NoShow", command.Id);
    await _notifier.NotifyStatusChangedSafelyAsync(order, _timeProvider, _logger);
    return Result.Success(new MarkOrderNoShowResponse(order.Id, order.Status));
  }
}

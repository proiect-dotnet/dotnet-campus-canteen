using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;

public class MarkOrderNoShowHandler : ICommandHandler<MarkOrderNoShowCommand, MarkOrderNoShowResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderNoShowHandler> _logger;
  private readonly TimeProvider _timeProvider;
  private readonly IUnitOfWork? _unitOfWork;

  public MarkOrderNoShowHandler(
      IOrderRepository repo,
      ILogger<MarkOrderNoShowHandler> logger,
      TimeProvider? timeProvider = null,
      IUnitOfWork? unitOfWork = null)
  {
    _repo = repo;
    _logger = logger;
    _timeProvider = timeProvider ?? TimeProvider.System;
    _unitOfWork = unitOfWork;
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

    async Task<Result<MarkOrderNoShowResponse>> PersistAsync()
    {
      var updateResult = await _repo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
        return Result.Failure<MarkOrderNoShowResponse>(updateResult.Error!);
      }

      return Result.Success(new MarkOrderNoShowResponse(order.Id, order.Status));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully marked Order with ID {Id} as NoShow", command.Id);
    return persistenceResult;
  }
}

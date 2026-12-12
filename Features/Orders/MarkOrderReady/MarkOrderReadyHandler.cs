using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderReady;

public class MarkOrderReadyHandler : ICommandHandler<MarkOrderReadyCommand, MarkOrderReadyResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderReadyHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;

  public MarkOrderReadyHandler(
    IOrderRepository repo,
    ILogger<MarkOrderReadyHandler> logger,
    IUnitOfWork? unitOfWork = null)
  {
    _repo = repo;
    _logger = logger;
    _unitOfWork = unitOfWork;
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

    async Task<Result<MarkOrderReadyResponse>> PersistAsync()
    {
      var updateResult = await _repo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
        return Result.Failure<MarkOrderReadyResponse>(updateResult.Error!);
      }

      return Result.Success(new MarkOrderReadyResponse(order.Id, order.Status));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully marked Order with ID {Id} as Ready", command.Id);
    return persistenceResult;
  }
}

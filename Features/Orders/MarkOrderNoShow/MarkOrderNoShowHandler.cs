using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;

public class MarkOrderNoShowHandler : ICommandHandler<MarkOrderNoShowCommand, MarkOrderNoShowResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderNoShowHandler> _logger;
  private readonly TimeProvider _timeProvider;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly LoyaltyService? _loyaltyService;

  public MarkOrderNoShowHandler(
      IOrderRepository repo,
      ILogger<MarkOrderNoShowHandler> logger,
      TimeProvider? timeProvider = null,
      IUnitOfWork? unitOfWork = null,
      LoyaltyService? loyaltyService = null)
  {
    _repo = repo;
    _logger = logger;
    _timeProvider = timeProvider ?? TimeProvider.System;
    _unitOfWork = unitOfWork;
    _loyaltyService = loyaltyService;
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
      // Forfeit any redeemed points (no refund) and reset the earning multiplier to 1.0x until the
      // next pickup. Staged before UpdateAsync so the account change and status change save together.
      if (_loyaltyService is not null)
      {
        var forfeit = await _loyaltyService.ForfeitAndResetAsync(order);
        if (forfeit.IsFailure)
        {
          _logger.LogWarning("Failed to apply loyalty NoShow consequence for Order {Id}: {Message}", command.Id, forfeit.Error!.Message);
          return Result.Failure<MarkOrderNoShowResponse>(forfeit.Error!);
        }
      }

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

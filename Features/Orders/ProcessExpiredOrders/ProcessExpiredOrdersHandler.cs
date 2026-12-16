using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;

namespace dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;

/// <summary>
/// Automatic / staff batch rule: every uncollected order (Placed, Cooking, AlmostReady, Ready)
/// whose pickup window has expired is marked as NoShow using TimeProvider.
/// </summary>
/// <remarks>
/// AwaitingPayment orders are intentionally NOT swept here: Order.IsDueForNoShow only matches
/// Placed/Cooking/AlmostReady/Ready, so an unpaid card order never becomes a NoShow. Expiring
/// abandoned AwaitingPayment orders (so they stop reserving a pickup slot) is a separate Wave 2
/// concern (restock-on-payment-failure / a dedicated AwaitingPayment sweep), not this task.
/// </remarks>
public class ProcessExpiredOrdersHandler : ICommandHandler<ProcessExpiredOrdersCommand, ProcessExpiredOrdersResponse>
{
  private readonly IOrderRepository _repo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<ProcessExpiredOrdersHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly LoyaltyService? _loyaltyService;

  public ProcessExpiredOrdersHandler(
      IOrderRepository repo,
      TimeProvider timeProvider,
      ILogger<ProcessExpiredOrdersHandler> logger,
      IUnitOfWork? unitOfWork = null,
      LoyaltyService? loyaltyService = null)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _logger = logger;
    _unitOfWork = unitOfWork;
    _loyaltyService = loyaltyService;
  }

  public async Task<Result<ProcessExpiredOrdersResponse>> HandleAsync(ProcessExpiredOrdersCommand command)
  {
    var now = _timeProvider.GetUtcNow();
    _logger.LogInformation("Checking for expired orders at {Now}", now);

    var orders = await _repo.GetAllAsync();
    var dueOrders = orders.Where(o => o.IsDueForNoShow(now)).ToList();

    var marked = new List<Guid>();
    foreach (var order in dueOrders)
    {
      var result = order.MarkAsNoShow(_timeProvider);
      if (result.IsFailure)
      {
        _logger.LogWarning("Failed to mark Order {Id} as NoShow: {Message}", order.Id, result.Error!.Message);
        continue;
      }

      // Wrap each order's update in its own transaction so one order's conflict rolls back
      // only that order (update + outbox drain together) and does not abort the batch.
      async Task<Result<Guid>> PersistAsync()
      {
        // Forfeit redeemed points and reset the multiplier for this NoShow, staged before the
        // order update so both save in the same per-order transaction.
        if (_loyaltyService is not null)
        {
          var forfeit = await _loyaltyService.ForfeitAndResetAsync(order);
          if (forfeit.IsFailure)
          {
            return Result.Failure<Guid>(forfeit.Error!);
          }
        }

        var updateResult = await _repo.UpdateAsync(order);
        if (updateResult.IsFailure)
        {
          return Result.Failure<Guid>(updateResult.Error!);
        }

        return Result.Success(order.Id);
      }

      var persistenceResult = _unitOfWork is null
          ? await PersistAsync()
          : await _unitOfWork.ExecuteAsync(PersistAsync);
      if (persistenceResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order {Id} in database: {Message}", order.Id, persistenceResult.Error!.Message);
        continue;
      }

      marked.Add(order.Id);
    }

    _logger.LogInformation("Marked {Count} expired orders as NoShow", marked.Count);
    return Result.Success(new ProcessExpiredOrdersResponse(now, marked));
  }
}

using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure.Time;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;

public class MarkOrderPickedUpHandler : ICommandHandler<MarkOrderPickedUpCommand, MarkOrderPickedUpResponse>
{
  private readonly IOrderRepository _repo;
  private readonly ILogger<MarkOrderPickedUpHandler> _logger;
  private readonly ICanteenClock _clock;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly LoyaltyService? _loyaltyService;
  private readonly TimeOnly _orderCutoff;

  public MarkOrderPickedUpHandler(
    IOrderRepository repo,
    ILogger<MarkOrderPickedUpHandler> logger,
    TimeProvider timeProvider,
    IUnitOfWork? unitOfWork = null,
    IOptionsSnapshot<OrdersOptions>? ordersOptions = null,
    LoyaltyService? loyaltyService = null,
    ICanteenClock? clock = null)
  {
    _repo = repo;
    _logger = logger;
    _clock = clock ?? CanteenClock.Default(timeProvider);
    _unitOfWork = unitOfWork;
    _loyaltyService = loyaltyService;

    // Resolve the configured cutoff the same way CreateOrderHandler does, so a configured
    // OrderCutoffHour/Minute is honoured here too instead of the static 10:00 default.
    var cutoffHour = ordersOptions?.Value?.OrderCutoffHour;
    var cutoffMinute = ordersOptions?.Value?.OrderCutoffMinute;
    _orderCutoff = cutoffHour is >= 0 and <= 23 && cutoffMinute is >= 0 and <= 59
        ? new TimeOnly(cutoffHour.Value, cutoffMinute.Value)
        : CreateOrderHandler.OrderCutoff;
  }

  public async Task<Result<MarkOrderPickedUpResponse>> HandleAsync(MarkOrderPickedUpCommand command)
  {
    _logger.LogInformation("Marking Order with ID {Id} as PickedUp", command.Id);

    // Pickup is not allowed before the configured cutoff — the kitchen is still accepting orders until then.
    // Measured in the canteen's local time zone (not the server's, which is UTC in production).
    var now = _clock.Now();
    if (TimeOnly.FromTimeSpan(now.TimeOfDay) < _orderCutoff)
    {
      var error = new Error(
        "PickupNotYetAllowed",
        $"Pickup is not allowed before {_orderCutoff}. Current time: {now:HH:mm}");
      _logger.LogWarning("Cannot mark order as picked up before {Cutoff}: {Message}", _orderCutoff, error.Message);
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
      // Stage the loyalty award (account + ledger) on the net paid (FinalTotal) first, then let
      // UpdateAsync's SaveChanges persist the status change and the staged loyalty entities in one
      // write, inside the ambient transaction. Idempotent via the ledger unique index.
      if (_loyaltyService is not null)
      {
        var award = await _loyaltyService.AwardForOrderAsync(order);
        if (award.IsFailure)
        {
          _logger.LogWarning("Failed to award loyalty points for Order {Id}: {Message}", command.Id, award.Error!.Message);
          return Result.Failure<MarkOrderPickedUpResponse>(award.Error!);
        }
      }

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

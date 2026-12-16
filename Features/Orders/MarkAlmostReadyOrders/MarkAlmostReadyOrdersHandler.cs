using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;

/// <summary>
/// Automatic rule: every Cooking order that is within the configured threshold of its estimated ready time
/// (or past it) becomes AlmostReady. It only ever calls Order.MarkAlmostReady, never MarkReady:
/// Ready is set by the kitchen only.
/// </summary>
public class MarkAlmostReadyOrdersHandler : ICommandHandler<MarkAlmostReadyOrdersCommand, MarkAlmostReadyOrdersResponse>
{
  private readonly IOrderRepository _repo;
  private readonly TimeProvider _timeProvider;
  private readonly TimeSpan _threshold;
  private readonly ILogger<MarkAlmostReadyOrdersHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;

  public MarkAlmostReadyOrdersHandler(
      IOrderRepository repo,
      TimeProvider timeProvider,
      IOptionsSnapshot<ReadyTimeOptions> options,
      ILogger<MarkAlmostReadyOrdersHandler> logger,
      IUnitOfWork? unitOfWork = null)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _threshold = TimeSpan.FromMinutes(Math.Max(0, options.Value.AlmostReadyThresholdMinutes));
    _logger = logger;
    _unitOfWork = unitOfWork;
  }

  public async Task<Result<MarkAlmostReadyOrdersResponse>> HandleAsync(MarkAlmostReadyOrdersCommand command)
  {
    var now = _timeProvider.GetUtcNow();
    _logger.LogInformation("Checking Cooking orders for AlmostReady at {Now} (threshold {Threshold})", now, _threshold);

    var orders = await _repo.GetAllAsync();
    var dueOrders = orders.Where(o => o.IsDueForAlmostReady(now, _threshold)).ToList();

    var marked = new List<Guid>();
    foreach (var order in dueOrders)
    {
      var transitionResult = order.MarkAlmostReady();
      if (transitionResult.IsFailure)
      {
        _logger.LogWarning("Invalid order status transition for Order {Id}: {Message}", order.Id, transitionResult.Error!.Message);
        continue;
      }

      // Wrap each order's update in its own transaction so one order's conflict rolls back
      // only that order (update + outbox drain together) and does not abort the batch.
      async Task<Result<Guid>> PersistAsync()
      {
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
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", order.Id, persistenceResult.Error!.Message);
        continue;
      }

      marked.Add(order.Id);
    }

    _logger.LogInformation("Marked {Count} orders as AlmostReady", marked.Count);
    return Result.Success(new MarkAlmostReadyOrdersResponse(now, marked));
  }
}

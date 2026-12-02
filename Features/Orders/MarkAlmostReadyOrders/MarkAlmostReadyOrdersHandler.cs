using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.Notifications;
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
  private readonly IOrderStatusNotifier _notifier;

  public MarkAlmostReadyOrdersHandler(
      IOrderRepository repo,
      TimeProvider timeProvider,
      IOptions<ReadyTimeOptions> options,
      ILogger<MarkAlmostReadyOrdersHandler> logger,
      IOrderStatusNotifier notifier)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _threshold = TimeSpan.FromMinutes(Math.Max(0, options.Value.AlmostReadyThresholdMinutes));
    _logger = logger;
    _notifier = notifier;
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

      var updateResult = await _repo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", order.Id, updateResult.Error!.Message);
        continue;
      }

      marked.Add(order.Id);
      await _notifier.NotifyStatusChangedSafelyAsync(order, _timeProvider, _logger);
    }

    _logger.LogInformation("Marked {Count} orders as AlmostReady", marked.Count);
    return Result.Success(new MarkAlmostReadyOrdersResponse(now, marked));
  }
}

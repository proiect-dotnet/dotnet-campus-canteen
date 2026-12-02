using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.Notifications;

namespace dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;

/// <summary>
/// Automatic / staff batch rule: every uncollected order (Placed, Cooking, AlmostReady, Ready)
/// whose pickup window has expired is marked as NoShow using TimeProvider.
/// </summary>
public class ProcessExpiredOrdersHandler : ICommandHandler<ProcessExpiredOrdersCommand, ProcessExpiredOrdersResponse>
{
  private readonly IOrderRepository _repo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<ProcessExpiredOrdersHandler> _logger;
  private readonly IOrderStatusNotifier _notifier;

  public ProcessExpiredOrdersHandler(
      IOrderRepository repo,
      TimeProvider timeProvider,
      ILogger<ProcessExpiredOrdersHandler> logger,
      IOrderStatusNotifier notifier)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _logger = logger;
    _notifier = notifier;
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

      var updateResult = await _repo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order {Id} in database: {Message}", order.Id, updateResult.Error!.Message);
        continue;
      }

      marked.Add(order.Id);
      await _notifier.NotifyStatusChangedSafelyAsync(order, _timeProvider, _logger);
    }

    _logger.LogInformation("Marked {Count} expired orders as NoShow", marked.Count);
    return Result.Success(new ProcessExpiredOrdersResponse(now, marked));
  }
}

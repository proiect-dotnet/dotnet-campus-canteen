using dotnet_campus_canteen.Features.Common;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;

/// <summary>
/// Runs the MarkAlmostReadyOrders command every ReadyTime:BackgroundCheckIntervalSeconds.
/// Disabled with ReadyTime:BackgroundCheckEnabled = false (see appsettings.Testing.json).
/// </summary>
public class AlmostReadyBackgroundService : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly TimeProvider _timeProvider;
  private readonly ReadyTimeOptions _options;
  private readonly ILogger<AlmostReadyBackgroundService> _logger;

  public AlmostReadyBackgroundService(
      IServiceScopeFactory scopeFactory,
      TimeProvider timeProvider,
      IOptions<ReadyTimeOptions> options,
      ILogger<AlmostReadyBackgroundService> logger)
  {
    _scopeFactory = scopeFactory;
    _timeProvider = timeProvider;
    _options = options.Value;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_options.BackgroundCheckEnabled)
    {
      _logger.LogInformation("AlmostReady background check is disabled");
      return;
    }

    var interval = TimeSpan.FromSeconds(Math.Max(1, _options.BackgroundCheckIntervalSeconds));
    _logger.LogInformation("AlmostReady background check runs every {Interval}", interval);
    using var timer = new PeriodicTimer(interval, _timeProvider);

    try
    {
      while (await timer.WaitForNextTickAsync(stoppingToken))
      {
        try
        {
          using var scope = _scopeFactory.CreateScope();
          var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<MarkAlmostReadyOrdersCommand, MarkAlmostReadyOrdersResponse>>();
          await handler.HandleAsync(new MarkAlmostReadyOrdersCommand());
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "AlmostReady background check failed: {Message}", ex.Message);
        }
      }
    }
    catch (OperationCanceledException)
    {
      // Application is shutting down.
    }
  }
}

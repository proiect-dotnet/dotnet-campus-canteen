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
  private readonly IOptionsMonitor<ReadyTimeOptions> _options;
  private readonly ILogger<AlmostReadyBackgroundService> _logger;

  public AlmostReadyBackgroundService(
      IServiceScopeFactory scopeFactory,
      TimeProvider timeProvider,
      IOptionsMonitor<ReadyTimeOptions> options,
      ILogger<AlmostReadyBackgroundService> logger)
  {
    _scopeFactory = scopeFactory;
    _timeProvider = timeProvider;
    _options = options;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    // Re-read enabled/interval each loop so a runtime edit to ReadyTime via the admin settings
    // endpoint takes effect without restarting the app. IOptionsMonitor re-binds the effective
    // (overlaid) configuration; a singleton background service cannot inject IOptionsSnapshot.
    if (!_options.CurrentValue.BackgroundCheckEnabled)
    {
      _logger.LogInformation("AlmostReady background check is disabled");
    }

    while (!stoppingToken.IsCancellationRequested)
    {
      var current = _options.CurrentValue;
      if (!current.BackgroundCheckEnabled)
      {
        // Poll at a steady cadence for a re-enable without a restart.
        try
        {
          await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, current.BackgroundCheckIntervalSeconds)), _timeProvider, stoppingToken);
        }
        catch (OperationCanceledException)
        {
          return;
        }

        continue;
      }

      var interval = TimeSpan.FromSeconds(Math.Max(1, current.BackgroundCheckIntervalSeconds));
      try
      {
        await Task.Delay(interval, _timeProvider, stoppingToken);
      }
      catch (OperationCanceledException)
      {
        return;
      }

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
}

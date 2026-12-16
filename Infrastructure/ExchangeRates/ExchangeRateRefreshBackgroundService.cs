using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Refreshes the cached RON-per-EUR rate on a timer (default once a day). On each tick it
/// resolves the provider in a scope, fetches, validates, and upserts the cached row with
/// FetchedAt = now. Disabled with ExchangeRate:RefreshEnabled = false (off in Testing, so no
/// outbound HTTP call is ever made there). Mirrors AlmostReadyBackgroundService: BackgroundService
/// + PeriodicTimer(interval, TimeProvider), scoped resolution per tick, try/catch per tick,
/// OperationCanceledException on shutdown. A failed fetch never throws out of the tick — the
/// converter keeps using the previous cached value or the fixed fallback.
/// </summary>
public class ExchangeRateRefreshBackgroundService : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly TimeProvider _timeProvider;
  private readonly ExchangeRateOptions _options;
  private readonly ILogger<ExchangeRateRefreshBackgroundService> _logger;

  public ExchangeRateRefreshBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<ExchangeRateOptions> options,
    ILogger<ExchangeRateRefreshBackgroundService> logger)
  {
    _scopeFactory = scopeFactory;
    _timeProvider = timeProvider;
    _options = options.Value;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_options.RefreshEnabled)
    {
      _logger.LogInformation("Exchange-rate refresh is disabled");
      return;
    }

    var interval = TimeSpan.FromHours(Math.Max(1, _options.RefreshIntervalHours));
    _logger.LogInformation("Exchange-rate refresh runs every {Interval}", interval);

    using var timer = new PeriodicTimer(interval, _timeProvider);
    try
    {
      // Refresh once immediately so a fresh deployment caches a rate without waiting a full
      // interval; the timer then handles subsequent refreshes. Inside the try so a shutdown
      // during this first refresh is handled as a clean cancellation, not a faulted service.
      await RefreshOnceAsync(stoppingToken);

      while (await timer.WaitForNextTickAsync(stoppingToken))
      {
        await RefreshOnceAsync(stoppingToken);
      }
    }
    catch (OperationCanceledException)
    {
      // Application is shutting down.
    }
  }

  private async Task RefreshOnceAsync(CancellationToken cancellationToken)
  {
    try
    {
      using var scope = _scopeFactory.CreateScope();
      var provider = scope.ServiceProvider.GetRequiredService<IExchangeRateProvider>();
      var store = scope.ServiceProvider.GetRequiredService<IExchangeRateStore>();

      var result = await provider.GetRonPerEurAsync(cancellationToken);
      if (result.IsFailure)
      {
        _logger.LogWarning(
          "Exchange-rate refresh failed ({Code}: {Message}); keeping fixed fallback.",
          result.Error!.Code, result.Error.Message);
        return;
      }

      var fetchedAt = _timeProvider.GetUtcNow();
      await store.UpsertAsync(_options.BaseCurrency, _options.QuoteCurrency, result.Value, fetchedAt, cancellationToken);

      _logger.LogInformation(
        "Exchange-rate refreshed: 1 {Base} = {Rate} {Quote} at {FetchedAt:o}.",
        _options.BaseCurrency, result.Value, _options.QuoteCurrency, fetchedAt);
    }
    catch (OperationCanceledException)
    {
      throw; // Let shutdown propagate to the timer loop.
    }
    catch (Exception ex)
    {
      // Never throw out of a tick: a bad refresh must not crash the host.
      _logger.LogWarning(ex, "Exchange-rate refresh threw; keeping fixed fallback.");
    }
  }
}

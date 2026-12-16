using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.StockAlerts.Realtime;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.StockAlerts.CheckStockAlerts;

public record CheckStockAlertsCommand;

public record CheckStockAlertsResponse(StockAlertsResponse State, IReadOnlyList<StockAlertChangeDto> Sent);

/// <summary>
/// Evaluates the stock, updates the alert book (de-duplication + cooldown) and pushes the new alerts to the
/// kitchen over SignalR (/hubs/stock). Run by the background check and by POST /api/v2/kitchen/stock-alerts/check.
/// Does not use the outbox / RabbitMQ path, so it works the same when RabbitMQ is disabled.
/// </summary>
public class CheckStockAlertsHandler : ICommandHandler<CheckStockAlertsCommand, CheckStockAlertsResponse>
{
  private readonly IStockAlertEvaluator _evaluator;
  private readonly StockAlertState _state;
  private readonly IStockAlertNotifier _notifier;
  private readonly TimeProvider _timeProvider;
  private readonly StockAlertOptions _options;
  private readonly ILogger<CheckStockAlertsHandler> _logger;

  public CheckStockAlertsHandler(
    IStockAlertEvaluator evaluator,
    StockAlertState state,
    IStockAlertNotifier notifier,
    TimeProvider timeProvider,
    IOptions<StockAlertOptions> options,
    ILogger<CheckStockAlertsHandler> logger)
  {
    _evaluator = evaluator;
    _state = state;
    _notifier = notifier;
    _timeProvider = timeProvider;
    _options = options.Value;
    _logger = logger;
  }

  public async Task<Result<CheckStockAlertsResponse>> HandleAsync(CheckStockAlertsCommand command)
  {
    var evaluation = await _evaluator.EvaluateAsync();
    if (evaluation.IsFailure)
    {
      return Result.Failure<CheckStockAlertsResponse>(evaluation.Error!);
    }

    var (response, risks) = evaluation.Value;
    var changes = _state.Update(risks, _timeProvider.GetUtcNow(), _options.GetEffectiveCooldown());
    var sent = changes
      .Select(c => new StockAlertChangeDto(c.Ingredient, c.Level, c.PreviousLevel, c.InStock, c.Needed, c.Missing, c.Resolved, c.OccurredAt))
      .ToList();

    if (sent.Count > 0)
    {
      foreach (var change in sent)
      {
        _logger.LogWarning(
          "Stock alert for Ingredient {Ingredient}: {PreviousLevel} -> {Level}, in stock {InStock}, needed {Needed}, missing {Missing}",
          change.Ingredient, change.PreviousLevel, change.Level, change.InStock, change.Needed, change.Missing);
      }

      await _notifier.NotifyAsync(sent);
    }

    // The "since" of the active alerts is read again from the book so it reflects this update.
    var since = _state.SinceByIngredient();
    var active = response.Active
      .Select(a => a with { Since = since.TryGetValue(a.Ingredient, out var s) ? s : a.Since })
      .ToList();
    return Result.Success(new CheckStockAlertsResponse(response with { Active = active }, sent));
  }
}

public class CheckStockAlertsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/check", Handle);
  }

  private static async Task<Results<Ok<CheckStockAlertsResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    ICommandHandler<CheckStockAlertsCommand, CheckStockAlertsResponse> handler)
  {
    var result = await handler.HandleAsync(new CheckStockAlertsCommand());
    return result.IsFailure
      ? result.Error!.ToHttpResult<Ok<CheckStockAlertsResponse>>()
      : TypedResults.Ok(result.Value);
  }
}

/// <summary>
/// Runs the check every StockAlerts:CheckIntervalSeconds. Disabled with StockAlerts:BackgroundCheckEnabled = false
/// (see appsettings.Testing.json). Same shape as AlmostReadyBackgroundService.
/// </summary>
public class StockAlertBackgroundService : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly TimeProvider _timeProvider;
  private readonly StockAlertOptions _options;
  private readonly ILogger<StockAlertBackgroundService> _logger;

  public StockAlertBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<StockAlertOptions> options,
    ILogger<StockAlertBackgroundService> logger)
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
      _logger.LogInformation("Stock alert background check is disabled");
      return;
    }

    var interval = _options.GetEffectiveCheckInterval();
    _logger.LogInformation("Stock alert background check runs every {Interval}", interval);
    using var timer = new PeriodicTimer(interval, _timeProvider);

    try
    {
      while (await timer.WaitForNextTickAsync(stoppingToken))
      {
        await RunOnceAsync();
      }
    }
    catch (OperationCanceledException)
    {
      // Application is shutting down.
    }
  }

  internal async Task RunOnceAsync()
  {
    try
    {
      using var scope = _scopeFactory.CreateScope();
      var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CheckStockAlertsCommand, CheckStockAlertsResponse>>();
      await handler.HandleAsync(new CheckStockAlertsCommand());
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Stock alert background check failed: {Message}", ex.Message);
    }
  }
}

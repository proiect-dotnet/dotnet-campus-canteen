using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.StockAlerts;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.StockAlerts;

/// <summary>Sent as numbers: Level / PreviousLevel 0 Ok, 1 Warning, 2 Critical. Ingredient is a string, like everywhere else.</summary>
public record StockAlertChangeDto(
  Ingredient Ingredient,
  StockLevel Level,
  StockLevel PreviousLevel,
  int InStock,
  int Needed,
  int Missing,
  bool Resolved,
  DateTimeOffset OccurredAt);

public record IngredientRiskDto(Ingredient Ingredient, int InStock, int Needed, int Missing, StockLevel Level);

public record ActiveStockAlertDto(Ingredient Ingredient, StockLevel Level, DateTimeOffset Since);

/// <summary>
/// Stock against the need still to come for <see cref="Date"/> (tomorrow, the first day the forecast covers).
/// Items: every ingredient, worst first. Active: the ingredients in Warning or Critical right now.
/// </summary>
public record StockAlertsResponse(
  DateOnly Date,
  DateTimeOffset EvaluatedAt,
  int WarningMarginPercent,
  bool UsesPublishedMenu,
  int MenuItemCount,
  int PredictedPortions,
  int OrderedPortions,
  IReadOnlyList<IngredientRiskDto> Items,
  IReadOnlyList<ActiveStockAlertDto> Active);

/// <summary>Singleton: the alert book shared by the background check and POST .../check, guarded by a lock.</summary>
public sealed class StockAlertState
{
  private readonly object _gate = new();
  private readonly StockAlertBook _book = new();

  public IReadOnlyList<StockAlertChange> Update(IEnumerable<IngredientRisk> risks, DateTimeOffset now, TimeSpan cooldown)
  {
    lock (_gate)
    {
      return _book.Update(risks, now, cooldown);
    }
  }

  public IReadOnlyDictionary<Ingredient, DateTimeOffset> SinceByIngredient()
  {
    lock (_gate)
    {
      return _book.Active.ToDictionary(a => a.Ingredient, a => a.Since);
    }
  }
}

public interface IStockAlertEvaluator
{
  /// <summary>Read-only: computes the current levels without sending anything.</summary>
  Task<Result<(StockAlertsResponse Response, IReadOnlyList<IngredientRisk> Risks)>> EvaluateAsync();
}

public class StockAlertEvaluator : IStockAlertEvaluator
{
  private readonly IStockDemandService _demand;
  private readonly StockAlertState _state;
  private readonly TimeProvider _timeProvider;
  private readonly StockAlertOptions _options;

  public StockAlertEvaluator(IStockDemandService demand, StockAlertState state, TimeProvider timeProvider, IOptions<StockAlertOptions> options)
  {
    _demand = demand;
    _state = state;
    _timeProvider = timeProvider;
    _options = options.Value;
  }

  public async Task<Result<(StockAlertsResponse Response, IReadOnlyList<IngredientRisk> Risks)>> EvaluateAsync()
  {
    var demandResult = await _demand.GetDemandAsync(_demand.NextForecastDay());
    if (demandResult.IsFailure)
    {
      return Result.Failure<(StockAlertsResponse, IReadOnlyList<IngredientRisk>)>(demandResult.Error!);
    }

    var demand = demandResult.Value;
    var margin = _options.GetEffectiveWarningMarginPercent();
    var risks = StockRiskCalculator.Evaluate(demand.Comparison, margin);
    var now = _timeProvider.GetUtcNow();
    var since = _state.SinceByIngredient();

    var response = new StockAlertsResponse(
      demand.Date,
      now,
      margin,
      demand.UsesPublishedMenu,
      demand.MenuItemCount,
      demand.PredictedPortions,
      demand.OrderedPortions,
      risks.Select(r => new IngredientRiskDto(r.Ingredient, r.InStock, r.Needed, r.Missing, r.Level)).ToList(),
      risks
        .Where(r => r.Level != StockLevel.Ok)
        .Select(r => new ActiveStockAlertDto(r.Ingredient, r.Level, since.TryGetValue(r.Ingredient, out var s) ? s : now))
        .ToList());

    return Result.Success<(StockAlertsResponse, IReadOnlyList<IngredientRisk>)>((response, risks));
  }
}

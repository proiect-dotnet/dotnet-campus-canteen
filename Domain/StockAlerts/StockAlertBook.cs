using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.StockAlerts;

/// <summary>An alert to push to the kitchen. Resolved = the ingredient is back to Ok.</summary>
public sealed record StockAlertChange(
  Ingredient Ingredient,
  StockLevel Level,
  StockLevel PreviousLevel,
  int InStock,
  int Needed,
  int Missing,
  bool Resolved,
  DateTimeOffset OccurredAt);

/// <summary>An ingredient that is currently in Warning or Critical.</summary>
public sealed record ActiveStockAlert(Ingredient Ingredient, StockLevel Level, DateTimeOffset Since);

/// <summary>
/// Remembers which alerts were already sent so the kitchen is not spammed. Not thread-safe: the caller locks.
///  - one alert when an ingredient ENTERS a level (Warning or Critical); nothing while it stays there;
///  - the same ingredient + level is not sent again within the cooldown (e.g. flapping around a threshold);
///  - one "resolved" message when the ingredient goes back to Ok.
/// The state lives in memory: after a restart, alerts that are still true are sent once more.
/// </summary>
public sealed class StockAlertBook
{
  private readonly Dictionary<Ingredient, ActiveStockAlert> _active = [];
  private readonly Dictionary<(Ingredient, StockLevel), DateTimeOffset> _lastSent = [];

  public IReadOnlyList<ActiveStockAlert> Active =>
    _active.Values.OrderByDescending(a => a.Level).ThenBy(a => a.Ingredient).ToList();

  public IReadOnlyList<StockAlertChange> Update(IEnumerable<IngredientRisk> risks, DateTimeOffset now, TimeSpan cooldown)
  {
    var changes = new List<StockAlertChange>();
    foreach (var risk in risks)
    {
      var previousLevel = _active.TryGetValue(risk.Ingredient, out var current) ? current.Level : StockLevel.Ok;
      if (risk.Level == previousLevel)
      {
        continue;
      }

      if (risk.Level == StockLevel.Ok)
      {
        _active.Remove(risk.Ingredient);
        changes.Add(Change(risk, previousLevel, resolved: true, now));
        continue;
      }

      _active[risk.Ingredient] = new ActiveStockAlert(risk.Ingredient, risk.Level, current?.Since ?? now);

      var key = (risk.Ingredient, risk.Level);
      if (_lastSent.TryGetValue(key, out var sentAt) && now - sentAt < cooldown)
      {
        continue;
      }

      _lastSent[key] = now;
      changes.Add(Change(risk, previousLevel, resolved: false, now));
    }

    return changes;
  }

  private static StockAlertChange Change(IngredientRisk risk, StockLevel previousLevel, bool resolved, DateTimeOffset now) =>
    new(risk.Ingredient, risk.Level, previousLevel, risk.InStock, risk.Needed, risk.Missing, resolved, now);
}

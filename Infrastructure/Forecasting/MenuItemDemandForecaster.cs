using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

// One model per menu item, fitted per call on that item's own series. Stateless, like SsaDemandForecaster.
public class MenuItemDemandForecaster : IMenuItemDemandForecaster
{
  private readonly IOrderHistoryProvider _historyProvider;
  private readonly IDemandForecaster _forecaster;
  private readonly ILogger<MenuItemDemandForecaster> _logger;

  public MenuItemDemandForecaster(IOrderHistoryProvider historyProvider, IDemandForecaster forecaster, ILogger<MenuItemDemandForecaster> logger)
  {
    _historyProvider = historyProvider;
    _forecaster = forecaster;
    _logger = logger;
  }

  public IReadOnlyList<MenuItemForecast> Forecast(IReadOnlyCollection<MenuItem> menuItems, int horizon)
  {
    var total = _historyProvider.GetDailyOrderCounts();
    var histories = _historyProvider.GetDailySalesByMenuItem(menuItems.Select(i => i.Id).ToList());
    var report = EvaluateAndLog(menuItems, total, histories);
    var methods = report.MenuItems.ToDictionary(e => e.MenuItemId, e => e.Method);
    var firstDay = total[^1].Date.AddDays(1);

    return histories
      .Select(item =>
      {
        var method = methods[item.MenuItemId];
        var series = item.History.Select(h => h.Orders).ToList();
        var points = method == ForecastMethod.Ssa
          ? _forecaster.ForecastWithInterval(series, horizon)
          : BaselineForecaster.Forecast(series, horizon);
        return new MenuItemForecast(item.MenuItemId, method, firstDay, points);
      })
      .ToList();
  }

  public ForecastEvaluationReport Evaluate(IReadOnlyCollection<MenuItem> menuItems)
  {
    var total = _historyProvider.GetDailyOrderCounts();
    var histories = _historyProvider.GetDailySalesByMenuItem(menuItems.Select(i => i.Id).ToList());
    return EvaluateAndLog(menuItems, total, histories);
  }

  private ForecastEvaluationReport EvaluateAndLog(IReadOnlyCollection<MenuItem> menuItems, IReadOnlyList<DailyOrderCount> total, IReadOnlyList<MenuItemSalesHistory> histories)
  {
    var report = ForecastEvaluator.EvaluateAll(_forecaster, total.Select(h => h.Orders).ToList(), histories);
    var names = menuItems.ToDictionary(i => i.Id, i => i.Name);

    Log("TOTAL", report.Total, ForecastMethod.Ssa);
    foreach (var evaluation in report.MenuItems)
    {
      Log(names[evaluation.MenuItemId], evaluation.Evaluation, evaluation.Method);
    }

    return report;
  }

  private void Log(string series, ForecastEvaluation? evaluation, string method)
  {
    if (evaluation is null)
    {
      _logger.LogInformation("Forecast evaluation for {Series}: too little history for a holdout test, using method {Method}", series, ForecastMethod.Baseline);
      return;
    }

    var level = evaluation.BeatsBaseline ? LogLevel.Information : LogLevel.Warning;
    _logger.Log(level, "Forecast evaluation for {Series}: model MAE {ModelMae:F2}, baseline MAE {BaselineMae:F2}, beatsBaseline {BeatsBaseline}, using method {Method}", series, evaluation.ModelMae, evaluation.BaselineMae, evaluation.BeatsBaseline, method);
  }
}

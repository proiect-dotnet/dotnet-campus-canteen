using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.StockAlerts;
using dotnet_campus_canteen.Domain.Stocks;

namespace dotnet_campus_canteen.Features.StockAlerts;

/// <summary>
/// Ingredient need still to come for one day, compared with the current stock.
/// Reuses the existing per-dish forecast and <see cref="StockNeedsCalculator"/>; nothing is rewritten.
/// </summary>
public sealed record StockDemand(
  DateOnly Date,
  int MenuItemCount,
  bool UsesPublishedMenu,
  int PredictedPortions,
  int OrderedPortions,
  int RemainingPortions,
  IReadOnlyDictionary<Ingredient, int> Needs,
  IReadOnlyDictionary<Ingredient, int> Stock,
  IReadOnlyList<IngredientNeed> Comparison);

public interface IStockDemandService
{
  /// <summary>The first day the forecast covers: tomorrow in the server's local calendar.</summary>
  DateOnly NextForecastDay();

  Task<Result<StockDemand>> GetDemandAsync(DateOnly date);
}

public class StockDemandService : IStockDemandService
{
  private readonly IMenuItemDemandForecaster _forecaster;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IDailyMenuRepository _dailyMenuRepo;
  private readonly IOrderRepository _orderRepo;
  private readonly IStockRepository _stockRepo;
  private readonly TimeProvider _timeProvider;

  public StockDemandService(
    IMenuItemDemandForecaster forecaster,
    IMenuItemRepository menuItemRepo,
    IDailyMenuRepository dailyMenuRepo,
    IOrderRepository orderRepo,
    IStockRepository stockRepo,
    TimeProvider timeProvider)
  {
    _forecaster = forecaster;
    _menuItemRepo = menuItemRepo;
    _dailyMenuRepo = dailyMenuRepo;
    _orderRepo = orderRepo;
    _stockRepo = stockRepo;
    _timeProvider = timeProvider;
  }

  // Same "today" as the menu suggestion and the 10:00 cutoff: the local date of the injected clock.
  private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);

  public DateOnly NextForecastDay() => Today().AddDays(1);

  public async Task<Result<StockDemand>> GetDemandAsync(DateOnly date)
  {
    // The forecast starts tomorrow (its history ends today), so the day must be 1..14 days ahead.
    var daysAhead = date.DayNumber - Today().DayNumber;
    var horizon = ForecastHorizon.Validate(daysAhead);
    if (horizon.IsFailure)
    {
      return Result.Failure<StockDemand>(new Error(
        "InvalidStockDemandDate",
        $"Date must be between tomorrow and {ForecastHorizon.MaxDays} days ahead | Provided Date: {date:yyyy-MM-dd}"));
    }

    // The published menu of that day when there is one, otherwise the whole catalog (like /forecast/stock-needs).
    var menu = await _dailyMenuRepo.GetByDateAsync(date);
    var usesMenu = menu is not null && menu.MenuItemIds.Count > 0;
    var menuItems = usesMenu ? await _menuItemRepo.GetByIdsAsync(menu!.MenuItemIds) : await _menuItemRepo.GetAllAsync();

    var predicted = _forecaster.Forecast(menuItems, daysAhead)
      .ToDictionary(f => f.MenuItemId, f => Math.Max(0, f.Points[daysAhead - 1].Predicted));

    // Orders already placed for that day have taken their ingredients from the stock at order time.
    var dayStart = date.ToDateTime(TimeOnly.MinValue);
    var ordered = (await _orderRepo.GetActiveByPickupDateRangeAsync(dayStart, dayStart.AddDays(1)))
      .SelectMany(o => o.Lines)
      .GroupBy(l => l.MenuItemId)
      .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

    var remaining = StockRiskCalculator.RemainingPortions(predicted, ordered);
    var needs = StockNeedsCalculator.CalculateNeeds(menuItems, remaining);
    var stock = await _stockRepo.GetAllStocksAsync();

    return Result.Success(new StockDemand(
      date,
      menuItems.Count,
      usesMenu,
      predicted.Values.Sum(),
      menuItems.Sum(m => ordered.GetValueOrDefault(m.Id)),
      (int)remaining.Values.Sum(),
      needs,
      stock,
      StockNeedsCalculator.CompareWithStock(needs, stock)));
  }
}

using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;

public class GetStockNeedsHandler : IQueryHandler<GetStockNeedsQuery, GetStockNeedsResponse>
{
  private readonly IMenuItemDemandForecaster _forecaster;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<GetStockNeedsHandler> _logger;

  public GetStockNeedsHandler(
      IMenuItemDemandForecaster forecaster,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      ILogger<GetStockNeedsHandler> logger)
  {
    _forecaster = forecaster;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
  }

  public async Task<Result<GetStockNeedsResponse>> HandleAsync(GetStockNeedsQuery query)
  {
    var days = query.Days ?? ForecastHorizon.DefaultDays;
    _logger.LogInformation("Calculating stock needs for the next {Days} days", days);

    var validation = ForecastHorizon.Validate(days);
    if (validation.IsFailure)
    {
      _logger.LogWarning("Invalid forecast horizon {Days}: {Message}", days, validation.Error!.Message);
      return Result.Failure<GetStockNeedsResponse>(validation.Error!);
    }

    var menuItems = await _menuItemRepo.GetAllAsync();
    if (menuItems.Count == 0)
    {
      _logger.LogWarning("No MenuItems found: ingredient needs for {Days} days cannot be derived from the menu: {Message}", days, "Menu catalog is empty");
    }

    var predictedPortions = _forecaster.Forecast(menuItems, days)
      .ToDictionary(forecast => forecast.MenuItemId, forecast => (decimal)forecast.Points.Sum(p => p.Predicted));
    var totalOrders = (int)predictedPortions.Values.Sum();

    var needs = StockNeedsCalculator.CalculateNeeds(menuItems, predictedPortions);
    var comparison = StockNeedsCalculator.CompareWithStock(needs, await _stockRepo.GetAllStocksAsync());

    // kitchen notification: one warning per ingredient that will run short
    foreach (var item in comparison.Where(n => n.Shortage > 0))
    {
      _logger.LogWarning("Stock shortage for Ingredient {Ingredient}: needed {Needed}, in stock {InStock}, short by {Shortage} over the next {Days} days: {Message}",
        item.Ingredient, item.Needed, item.InStock, item.Shortage, days, $"Shortage of {item.Shortage} units");
    }

    var dtos = comparison.Select(n => new StockNeedDto(n.Ingredient, n.Needed, n.InStock, n.Shortage)).ToList();
    _logger.LogInformation("Successfully calculated stock needs for {TotalOrders} predicted orders over {Days} days", totalOrders, days);
    return Result.Success(new GetStockNeedsResponse(days, totalOrders, menuItems.Count, dtos));
  }
}

using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;

public class GetMenuItemForecastHandler : IQueryHandler<GetMenuItemForecastQuery, IReadOnlyList<GetMenuItemForecastResponse>>
{
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IMenuItemDemandForecaster _forecaster;
  private readonly ILogger<GetMenuItemForecastHandler> _logger;

  public GetMenuItemForecastHandler(IMenuItemRepository menuItemRepo, IMenuItemDemandForecaster forecaster, ILogger<GetMenuItemForecastHandler> logger)
  {
    _menuItemRepo = menuItemRepo;
    _forecaster = forecaster;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetMenuItemForecastResponse>>> HandleAsync(GetMenuItemForecastQuery query)
  {
    var days = query.Days ?? ForecastHorizon.DefaultDays;
    _logger.LogInformation("Forecasting menu item portions for the next {Days} days", days);

    var validation = ForecastHorizon.Validate(days);
    if (validation.IsFailure)
    {
      _logger.LogWarning("Invalid forecast horizon {Days}: {Message}", days, validation.Error!.Message);
      return Result.Failure<IReadOnlyList<GetMenuItemForecastResponse>>(validation.Error!);
    }

    var menuItems = await _menuItemRepo.GetAllAsync();
    if (query.MenuItemId is { } id && menuItems.All(item => item.Id != id))
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", id, error.Message);
      return Result.Failure<IReadOnlyList<GetMenuItemForecastResponse>>(error);
    }

    // Always the whole menu: a product's forecast must not depend on whether it was asked for alone.
    var names = menuItems.ToDictionary(item => item.Id, item => item.Name);
    IReadOnlyList<GetMenuItemForecastResponse> response = _forecaster.Forecast(menuItems, days)
      .Where(forecast => query.MenuItemId is not { } requested || forecast.MenuItemId == requested)
      .Select(forecast => new GetMenuItemForecastResponse(
        forecast.MenuItemId,
        names[forecast.MenuItemId],
        forecast.Method,
        forecast.Points
          .Select((point, i) => new MenuItemForecastDayDto(forecast.FirstDay.AddDays(i), point.Predicted, point.LowerBound, point.UpperBound))
          .ToList()))
      .ToList();

    _logger.LogInformation("Successfully forecast {Count} menu items over the next {Days} days", response.Count, days);
    return Result.Success(response);
  }
}

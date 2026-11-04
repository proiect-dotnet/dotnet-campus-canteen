using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Forecasting;

public interface IMenuItemDemandForecaster
{
  IReadOnlyList<MenuItemForecast> Forecast(IReadOnlyCollection<MenuItem> menuItems, int horizon);
  ForecastEvaluationReport Evaluate(IReadOnlyCollection<MenuItem> menuItems);
}

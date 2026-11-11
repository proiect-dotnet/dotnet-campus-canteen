using dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;
using dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;
using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;
using dotnet_campus_canteen.Features.Orders.ConfirmOrder;
using dotnet_campus_canteen.Features.Orders.DeleteOrder;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using dotnet_campus_canteen.Features.Orders.GetOrderStatus;
using dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;
using dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;
using dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;
using dotnet_campus_canteen.Features.Orders.MarkOrderReady;
using dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;
using dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;
using dotnet_campus_canteen.Features.Orders.UpdateOrder;
using dotnet_campus_canteen.Features.Stocks.GetStocks;
using dotnet_campus_canteen.Features.Stocks.UpdateStockCount;

namespace dotnet_campus_canteen.Features.Kitchen;

public static class KitchenEndpoints
{
  public static void MapKitchenEndpoints(this IEndpointRouteBuilder app)
  {
    foreach (var prefix in new[] { "/kitchen", "/api/v1/kitchen" })
    {
      var root = app.MapGroup(prefix);
      
      var orderGroup = root.MapGroup("/orders");
      UpdateOrderEndpoint.Map(orderGroup);
      DeleteOrderEndpoint.Map(orderGroup);
      GetOrdersEndpoint.Map(orderGroup);
      GetOrderByIdEndpoint.Map(orderGroup);
      GetOrderStatusEndpoint.Map(orderGroup);
      RemoveIngredientFromOrderEndpoint.Map(orderGroup);
      
      ConfirmOrderEndpoint.Map(orderGroup);
      MarkOrderReadyEndpoint.Map(orderGroup);
      MarkOrderPickedUpEndpoint.Map(orderGroup);
      MarkOrderNoShowEndpoint.Map(orderGroup);
      MarkAlmostReadyOrdersEndpoint.Map(orderGroup);
      ProcessExpiredOrdersEndpoint.Map(orderGroup);
      GetOrderReadyTimeEndpoint.Map(orderGroup);
      
      var dailyGroup = root.MapGroup("/dailymenus");
      CreateDailyMenuEndpoint.Map(dailyGroup);
      UpdateDailyMenuEndpoint.Map(dailyGroup);
      DeleteDailyMenuEndpoint.Map(dailyGroup);
      AddMenuItemToDailyMenuEndpoint.Map(dailyGroup);
      RemoveMenuItemFromDailyMenuEndpoint.Map(dailyGroup);
      GetDailyMenusEndpoint.Map(dailyGroup);
      GetDailyMenuByIdEndpoint.Map(dailyGroup);
      GetDailyMenuByDateEndpoint.Map(dailyGroup);
      GetDailyMenuSuggestionEndpoint.Map(dailyGroup);
      
      var menuGroup = root.MapGroup("/menuitem");
      CreateMenuItemEndpoint.Map(menuGroup);
      UpdateMenuItemEndpoint.Map(menuGroup);
      DeleteMenuItemEndpoint.Map(menuGroup);
      UpdateMenuItemNameEndpoint.Map(menuGroup);
      UpdateMenuItemPriceEndpoint.Map(menuGroup);
      UpdateMenuItemImgUrlEndpoint.Map(menuGroup);
      GetMenuItemsEndpoint.Map(menuGroup);
      GetMenuItemByIdEndpoint.Map(menuGroup);
      
      var stockGroup = root.MapGroup("/stocks");
      UpdateStockCountEndpoint.Map(stockGroup);
      GetStocksEndpoint.Map(stockGroup);
    }
  }
}

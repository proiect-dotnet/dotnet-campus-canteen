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
using dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;
using dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;
using dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;
using dotnet_campus_canteen.Features.Kitchen.GetKitchenFeedback;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features.Kitchen;

public static class KitchenEndpoints
{
  public static void MapKitchenEndpoints(this IEndpointRouteBuilder app)
  {
    const string v2KitchenPrefix = "/api/v2/kitchen";

    foreach (var prefix in new[] { "/kitchen", "/api/v1/kitchen", v2KitchenPrefix })
    {
      // Authorization is applied to the v2 surface only. v1 ("/kitchen",
      // "/api/v1/kitchen") stays fully anonymous. The shared *Endpoint.Map
      // methods never carry RequireAuthorization themselves; we apply it on the
      // v2 groups below so the v1 iterations are byte-for-byte anonymous.
      //
      // Kitchen policy map (v2 only):
      //   orders, stocks, forecast, and all menu/daily WRITE routes -> KitchenStaff
      //   read-only menu-item / daily-menu BROWSE routes            -> Authenticated
      // The read-only browse exception means a logged-in student can browse the
      // kitchen menu/daily surfaces (200) but cannot touch any write route (403).
      var isV2 = prefix == v2KitchenPrefix;

      var root = app.MapGroup(prefix);

      var orderGroup = root.MapGroup("/orders");
      if (isV2)
      {
        orderGroup.RequireAuthorization(AuthorizationPolicies.KitchenStaff);
      }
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

      // Daily menus: WRITE routes require KitchenStaff; the read-only browse
      // routes require only Authenticated. For v2 these live in two sibling
      // sub-groups under the same "/dailymenus" path so each can carry its own
      // policy; the browse GETs (GET /, GET /{id}, GET /date/{date}) never
      // collide with the writes (POST/PUT/DELETE).
      var dailyGroup = root.MapGroup("/dailymenus");
      if (isV2)
      {
        dailyGroup.RequireAuthorization(AuthorizationPolicies.KitchenStaff);
      }
      CreateDailyMenuEndpoint.Map(dailyGroup);
      UpdateDailyMenuEndpoint.Map(dailyGroup);
      DeleteDailyMenuEndpoint.Map(dailyGroup);
      AddMenuItemToDailyMenuEndpoint.Map(dailyGroup);
      RemoveMenuItemFromDailyMenuEndpoint.Map(dailyGroup);

      var dailyBrowseGroup = isV2
        ? root.MapGroup("/dailymenus").RequireAuthorization(AuthorizationPolicies.Authenticated)
        : dailyGroup;
      GetDailyMenusEndpoint.Map(dailyBrowseGroup);
      GetDailyMenuByIdEndpoint.Map(dailyBrowseGroup);
      GetDailyMenuByDateEndpoint.Map(dailyBrowseGroup);
      GetDailyMenuSuggestionEndpoint.Map(dailyBrowseGroup);

      // Menu items: same split as daily menus — WRITE routes require
      // KitchenStaff, read-only browse routes require only Authenticated.
      var menuGroup = root.MapGroup("/menuitem");
      if (isV2)
      {
        menuGroup.RequireAuthorization(AuthorizationPolicies.KitchenStaff);
      }
      CreateMenuItemEndpoint.Map(menuGroup);
      UpdateMenuItemEndpoint.Map(menuGroup);
      DeleteMenuItemEndpoint.Map(menuGroup);
      UpdateMenuItemNameEndpoint.Map(menuGroup);
      UpdateMenuItemPriceEndpoint.Map(menuGroup);
      UpdateMenuItemImgUrlEndpoint.Map(menuGroup);

      var menuBrowseGroup = isV2
        ? root.MapGroup("/menuitem").RequireAuthorization(AuthorizationPolicies.Authenticated)
        : menuGroup;
      GetMenuItemsEndpoint.Map(menuBrowseGroup);
      GetMenuItemByIdEndpoint.Map(menuBrowseGroup);

      var stockGroup = root.MapGroup("/stocks");
      if (isV2)
      {
        stockGroup.RequireAuthorization(AuthorizationPolicies.KitchenStaff);
      }
      UpdateStockCountEndpoint.Map(stockGroup);
      GetStocksEndpoint.Map(stockGroup);

      // Forecasting is kitchen-facing: expose it under the v2 kitchen group only.
      // v1 keeps its existing flat /api/v1/forecast surface (see ForecastEndpoints).
      if (prefix == v2KitchenPrefix)
      {
        var forecastGroup = root.MapGroup("/forecast").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
        GetOrderForecastEndpoint.Map(forecastGroup);
        GetMenuItemForecastEndpoint.Map(forecastGroup);
        GetStockNeedsEndpoint.Map(forecastGroup);

        var feedbackGroup = root.MapGroup("").RequireAuthorization(AuthorizationPolicies.KitchenStaff);
        GetKitchenFeedbackEndpoint.Map(feedbackGroup);
      }
    }
  }
}

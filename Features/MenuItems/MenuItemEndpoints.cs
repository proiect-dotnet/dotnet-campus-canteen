using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;
using dotnet_campus_canteen.Features.MenuItems.GetMenuItems;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;
using dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

namespace dotnet_campus_canteen.Features.MenuItems;

public static class MenuItemEndpoints
{
  public static void MapMenuItemEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/v1/menuitem");

    CreateMenuItemEndpoint.Map(group);
    GetMenuItemsEndpoint.Map(group);
    GetMenuItemByIdEndpoint.Map(group);
    UpdateMenuItemEndpoint.Map(group);
    DeleteMenuItemEndpoint.Map(group);
    UpdateMenuItemNameEndpoint.Map(group);
    UpdateMenuItemPriceEndpoint.Map(group);
    UpdateMenuItemImgUrlEndpoint.Map(group);

    var menuItemsGroup = app.MapGroup("/api/menu-items");
    CreateMenuItemEndpoint.Map(menuItemsGroup);
    GetMenuItemsEndpoint.Map(menuItemsGroup);
    GetMenuItemByIdEndpoint.Map(menuItemsGroup);
    UpdateMenuItemEndpoint.Map(menuItemsGroup);
    DeleteMenuItemEndpoint.Map(menuItemsGroup);
  }
}

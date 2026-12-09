using dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;
using dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;
using dotnet_campus_canteen.Features.DailyMenus.GetPickupWindows;
using dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;
using dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;
using dotnet_campus_canteen.Infrastructure.Authentication;

namespace dotnet_campus_canteen.Features.DailyMenus;

public static class DailyMenusEndpoints
{
  public static void MapDailyMenuEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/v1/dailymenus");

    CreateDailyMenuEndpoint.Map(group);
    GetDailyMenusEndpoint.Map(group);
    GetDailyMenuByIdEndpoint.Map(group);
    GetDailyMenuByDateEndpoint.Map(group);
    UpdateDailyMenuEndpoint.Map(group);
    DeleteDailyMenuEndpoint.Map(group);
    AddMenuItemToDailyMenuEndpoint.Map(group);
    RemoveMenuItemFromDailyMenuEndpoint.Map(group);

    var menusV2 = app.MapGroup("/api/v2/menus")
        .RequireAuthorization(AuthorizationPolicies.Authenticated);
    GetDailyMenuByDateEndpoint.MapAsMenuRoot(menusV2);
    GetPickupWindowsEndpoint.Map(menusV2);
  }
}

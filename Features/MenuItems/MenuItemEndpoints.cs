using dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

namespace dotnet_campus_canteen.Features.MenuItems;

public static class MenuItemEndpoints
{
  public static void MapMenuItemEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/menuitem");

    CreateMenuItemEndpoint.Map(group);
  }
}

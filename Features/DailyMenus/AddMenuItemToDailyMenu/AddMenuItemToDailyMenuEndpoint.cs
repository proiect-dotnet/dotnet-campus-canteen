using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;

public class AddMenuItemToDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/menuitems", Handle);
  }

  private static async Task<Results<Ok<AddMenuItemToDailyMenuResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      AddMenuItemToDailyMenuRequest request,
      [FromServices] ICommandHandler<AddMenuItemToDailyMenuCommand, AddMenuItemToDailyMenuResponse> handler)
  {
    var command = new AddMenuItemToDailyMenuCommand(id, request.MenuItemId);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<AddMenuItemToDailyMenuResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

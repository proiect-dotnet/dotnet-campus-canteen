using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;

public class RemoveMenuItemFromDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}/menuitems/{menuItemId:guid}", Handle);
  }

  private static async Task<Results<NoContent, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      Guid menuItemId,
      [FromServices] ICommandHandler<RemoveMenuItemFromDailyMenuCommand> handler)
  {
    var command = new RemoveMenuItemFromDailyMenuCommand(id, menuItemId);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<NoContent>();
    }

    return TypedResults.NoContent();
  }
}

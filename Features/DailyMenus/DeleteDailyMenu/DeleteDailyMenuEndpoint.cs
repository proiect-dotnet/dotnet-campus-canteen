using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;

public class DeleteDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static async Task<Results<NoContent, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] ICommandHandler<DeleteDailyMenuCommand> handler
      )
  {
    var result = await handler.HandleAsync(new DeleteDailyMenuCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<NoContent>();
    }

    return TypedResults.NoContent();
  }
}

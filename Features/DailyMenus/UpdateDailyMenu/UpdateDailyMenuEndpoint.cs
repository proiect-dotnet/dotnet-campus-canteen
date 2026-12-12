using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public class UpdateDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateDailyMenuResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateDailyMenuRequest request,
      [FromServices] ICommandHandler<UpdateDailyMenuCommand, UpdateDailyMenuResponse> handler
      )
  {
    var command = new UpdateDailyMenuCommand(id, request.MenuDate, request.Date);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateDailyMenuResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

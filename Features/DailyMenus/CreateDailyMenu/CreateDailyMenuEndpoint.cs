using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.CreateDailyMenu;

public class CreateDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateDailyMenuResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateDailyMenuRequest request,
      [FromServices] ICommandHandler<CreateDailyMenuCommand, CreateDailyMenuResponse> handler
      )
  {
    var command = new CreateDailyMenuCommand(request.Date);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateDailyMenuResponse>>();
    }

    return TypedResults.Created($"/api/v1/dailymenus/{result.Value.Id}", result.Value);
  }
}

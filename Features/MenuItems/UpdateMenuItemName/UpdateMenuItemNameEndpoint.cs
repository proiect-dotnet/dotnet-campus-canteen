using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;

public class UpdateMenuItemNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/name", Handle);
  }

  private static async Task<Results<Ok<UpdateMenuItemNameResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateMenuItemNameRequest request,
      [FromServices] ICommandHandler<UpdateMenuItemNameCommand, UpdateMenuItemNameResponse> handler
      )
  {
    var command = new UpdateMenuItemNameCommand(id, request.Name);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateMenuItemNameResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

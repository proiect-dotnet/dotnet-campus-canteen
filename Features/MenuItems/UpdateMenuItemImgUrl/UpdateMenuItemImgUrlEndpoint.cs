using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;

public class UpdateMenuItemImgUrlEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/imgurl", Handle);
  }

  private static async Task<Results<Ok<UpdateMenuItemImgUrlResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateMenuItemImgUrlRequest request,
      [FromServices] ICommandHandler<UpdateMenuItemImgUrlCommand, UpdateMenuItemImgUrlResponse> handler
      )
  {
    var command = new UpdateMenuItemImgUrlCommand(id, request.ImgUrl);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateMenuItemImgUrlResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

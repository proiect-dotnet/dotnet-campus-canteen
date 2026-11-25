using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

public class UpdateMenuItemPriceEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/price", Handle);
  }

  private static async Task<Results<Ok<UpdateMenuItemPriceResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateMenuItemPriceRequest request,
      [FromServices] ICommandHandler<UpdateMenuItemPriceCommand, UpdateMenuItemPriceResponse> handler
      )
  {
    var command = new UpdateMenuItemPriceCommand(id, request.Price, request.Currency);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateMenuItemPriceResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

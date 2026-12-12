using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public class UpdateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateMenuItemResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateMenuItemRequest request,
      [FromServices] ICommandHandler<UpdateMenuItemCommand, UpdateMenuItemResponse> handler
      )
  {
    var command = new UpdateMenuItemCommand(
      id,
      request.Name,
      request.Description,
      request.Price,
      request.Currency,
      request.ImgUrl,
      request.Ingredients,
      request.IngredientCounts,
      request.ExplicitAllergens,
      request.CustomAllergens,
      request.DietaryTags);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateMenuItemResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

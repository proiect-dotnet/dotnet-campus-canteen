using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public class CreateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateMenuItemResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateMenuItemRequest request,
      [FromServices] ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse> handler
      )
  {
    var command = new CreateMenuItemCommand(
      request.Price,
      request.Currency,
      request.Name,
      request.ImgUrl,
      request.Description,
      request.Ingredients,
      request.IngredientCounts,
      request.ExplicitAllergens,
      request.CustomAllergens,
      request.DietaryTags);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateMenuItemResponse>>();
    }

    return TypedResults.Created($"/api/v1/menuitem/{result.Value.Id}", result.Value);
  }
}

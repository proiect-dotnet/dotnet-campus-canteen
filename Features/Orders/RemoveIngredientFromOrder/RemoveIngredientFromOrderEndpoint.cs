using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;

public class RemoveIngredientFromOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/remove-ingredient", HandlePost);
    group.MapDelete("/{id:guid}/items/{menuItemId:guid}/ingredients/{ingredient}", HandleDelete);
  }

  private static async Task<Results<Ok<RemoveIngredientFromOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> HandlePost(
      Guid id,
      RemoveIngredientFromOrderRequest request,
      [FromServices] ICommandHandler<RemoveIngredientFromOrderCommand, RemoveIngredientFromOrderResponse> handler)
  {
    var command = new RemoveIngredientFromOrderCommand(id, request.MenuItemId, request.Ingredient);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<RemoveIngredientFromOrderResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }

  private static async Task<Results<Ok<RemoveIngredientFromOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> HandleDelete(
      Guid id,
      Guid menuItemId,
      Ingredient ingredient,
      [FromServices] ICommandHandler<RemoveIngredientFromOrderCommand, RemoveIngredientFromOrderResponse> handler)
  {
    var command = new RemoveIngredientFromOrderCommand(id, menuItemId, ingredient);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<RemoveIngredientFromOrderResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

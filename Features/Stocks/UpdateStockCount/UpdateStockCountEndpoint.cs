using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Stocks.UpdateStockCount;

public class UpdateStockCountEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{ingredient}", HandleByRoute);
    group.MapPut("/", HandleByBody);
    group.MapPost("/", HandleByBody);
  }

  private static async Task<Results<Ok<UpdateStockCountResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> HandleByRoute(
      Ingredient ingredient,
      UpdateStockCountRequest request,
      [FromServices] ICommandHandler<UpdateStockCountCommand, UpdateStockCountResponse> handler)
  {
    var command = new UpdateStockCountCommand(ingredient, request.Quantity);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStockCountResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }

  private static async Task<Results<Ok<UpdateStockCountResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> HandleByBody(
      UpdateStockCountRequest request,
      [FromServices] ICommandHandler<UpdateStockCountCommand, UpdateStockCountResponse> handler)
  {
    if (!request.Ingredient.HasValue)
    {
      return TypedResults.BadRequest("Ingredient must be specified.");
    }

    var command = new UpdateStockCountCommand(request.Ingredient.Value, request.Quantity);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStockCountResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

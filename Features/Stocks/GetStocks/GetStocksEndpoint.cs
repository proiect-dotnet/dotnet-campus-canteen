using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Stocks.GetStocks;

public class GetStocksEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", HandleAll);
    group.MapGet("/{ingredient}", HandleOne);
  }

  private static async Task<Results<Ok<IReadOnlyList<StockDto>>, BadRequest<string>, NotFound<string>, Conflict<string>>> HandleAll(
      [FromServices] IQueryHandler<GetStocksQuery, IReadOnlyList<StockDto>> handler)
  {
    var query = new GetStocksQuery();
    var result = await handler.HandleAsync(query);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<StockDto>>>();
    }

    return TypedResults.Ok(result.Value);
  }

  private static async Task<Results<Ok<IReadOnlyList<StockDto>>, BadRequest<string>, NotFound<string>, Conflict<string>>> HandleOne(
      Ingredient ingredient,
      [FromServices] IQueryHandler<GetStocksQuery, IReadOnlyList<StockDto>> handler)
  {
    var query = new GetStocksQuery(ingredient);
    var result = await handler.HandleAsync(query);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<StockDto>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

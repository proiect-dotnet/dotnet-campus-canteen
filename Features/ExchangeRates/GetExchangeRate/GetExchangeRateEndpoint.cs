using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;

public class GetExchangeRateEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<GetExchangeRateResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      [FromServices] IQueryHandler<GetExchangeRateQuery, GetExchangeRateResponse> handler)
  {
    var result = await handler.HandleAsync(new GetExchangeRateQuery());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetExchangeRateResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

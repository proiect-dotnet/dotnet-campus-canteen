using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.GetKitchenOfferClaims;

public class GetKitchenOfferClaimsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetKitchenOfferClaimsResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      IQueryHandler<GetKitchenOfferClaimsQuery, IReadOnlyList<GetKitchenOfferClaimsResponse>> handler)
  {
    var result = await handler.HandleAsync(new GetKitchenOfferClaimsQuery());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetKitchenOfferClaimsResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

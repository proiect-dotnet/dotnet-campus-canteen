using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.GetMyOfferClaims;

public class GetMyOfferClaimsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/offer-claims", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<OfferClaimResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      IQueryHandler<GetMyOfferClaimsQuery, IReadOnlyList<OfferClaimResponse>> handler)
  {
    var result = await handler.HandleAsync(new GetMyOfferClaimsQuery(user.GetUserId()));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<OfferClaimResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

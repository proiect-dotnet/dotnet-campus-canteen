using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.GetMyOffers;

public class GetMyOffersEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/offers", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetMyOffersResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      IQueryHandler<GetMyOffersQuery, IReadOnlyList<GetMyOffersResponse>> handler)
  {
    var result = await handler.HandleAsync(new GetMyOffersQuery(user.GetUserId()));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetMyOffersResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

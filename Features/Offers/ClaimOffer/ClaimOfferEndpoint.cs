using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

public class ClaimOfferEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/offers/{offerId:guid}/claim", Handle);
  }

  private static async Task<Results<Created<OfferClaimResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid offerId,
      ClaimsPrincipal user,
      ClaimOfferRequest? request,
      ICommandHandler<ClaimOfferCommand, OfferClaimResponse> handler)
  {
    var result = await handler.HandleAsync(new ClaimOfferCommand(user.GetUserId(), offerId, request?.AcknowledgeAllergens ?? false));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<OfferClaimResponse>>();
    }

    return TypedResults.Created("/api/v2/me/offer-claims", result.Value);
  }
}

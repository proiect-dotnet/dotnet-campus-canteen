using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;

public class MarkOfferClaimPickedUpEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/picked-up", Handle);
  }

  private static async Task<Results<Ok<MarkOfferClaimPickedUpResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      ICommandHandler<MarkOfferClaimPickedUpCommand, MarkOfferClaimPickedUpResponse> handler)
  {
    var result = await handler.HandleAsync(new MarkOfferClaimPickedUpCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<MarkOfferClaimPickedUpResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

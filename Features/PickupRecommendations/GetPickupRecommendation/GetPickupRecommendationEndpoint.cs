using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;

public class GetPickupRecommendationEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{date}/pickup-windows/recommendation", Handle);
  }

  private static async Task<Results<Ok<GetPickupRecommendationResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      DateOnly date,
      [FromQuery] Guid[]? menuItemIds,
      [FromServices] IQueryHandler<GetPickupRecommendationQuery, GetPickupRecommendationResponse> handler)
  {
    var result = await handler.HandleAsync(new GetPickupRecommendationQuery(date, menuItemIds ?? []));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetPickupRecommendationResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

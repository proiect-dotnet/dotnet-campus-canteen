using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.GetFoodRescueSummary;

public class GetFoodRescueSummaryEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/food-saved", Handle);
  }

  private static async Task<Results<Ok<GetFoodRescueSummaryResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      DateOnly? date,
      IQueryHandler<GetFoodRescueSummaryQuery, GetFoodRescueSummaryResponse> handler)
  {
    var result = await handler.HandleAsync(new GetFoodRescueSummaryQuery(date));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetFoodRescueSummaryResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

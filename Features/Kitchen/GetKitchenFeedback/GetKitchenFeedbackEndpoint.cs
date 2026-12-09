using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.Kitchen.GetKitchenFeedback;

public class GetKitchenFeedbackEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/feedback", Handle);
  }

  private static async Task<Results<Ok<GetKitchenFeedbackResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    int? limit,
    [FromServices] IQueryHandler<GetKitchenFeedbackQuery, GetKitchenFeedbackResponse> handler)
  {
    var result = await handler.HandleAsync(new GetKitchenFeedbackQuery(limit ?? 20));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetKitchenFeedbackResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

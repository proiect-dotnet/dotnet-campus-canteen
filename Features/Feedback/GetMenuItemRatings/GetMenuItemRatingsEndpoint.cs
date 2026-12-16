using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Feedback.GetMenuItemRatings;

public class GetMenuItemRatingsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/menuitems", Handle);
  }

  private static async Task<Results<Ok<GetMenuItemRatingsResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      int? comments,
      IQueryHandler<GetMenuItemRatingsQuery, GetMenuItemRatingsResponse> handler)
  {
    var result = await handler.HandleAsync(new GetMenuItemRatingsQuery(comments));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetMenuItemRatingsResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

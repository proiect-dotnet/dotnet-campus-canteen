using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuById;

public class GetDailyMenuByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetDailyMenuByIdResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] IQueryHandler<GetDailyMenuByIdQuery, GetDailyMenuByIdResponse> handler
      )
  {
    var result = await handler.HandleAsync(new GetDailyMenuByIdQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetDailyMenuByIdResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

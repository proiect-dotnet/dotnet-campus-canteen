using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuSuggestion;

public class GetDailyMenuSuggestionEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/suggestion", Handle);
  }

  private static async Task<Results<Ok<GetDailyMenuSuggestionResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      DateOnly? date,
      int? size,
      [FromServices] IQueryHandler<GetDailyMenuSuggestionQuery, GetDailyMenuSuggestionResponse> handler)
  {
    var result = await handler.HandleAsync(new GetDailyMenuSuggestionQuery(date, size));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetDailyMenuSuggestionResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Reports.GetDailyReport;

public class GetDailyReportEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/daily", Handle);
  }

  private static async Task<Results<Ok<GetDailyReportResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      DateOnly? date,
      [FromServices] IQueryHandler<GetDailyReportQuery, GetDailyReportResponse> handler)
  {
    var result = await handler.HandleAsync(new GetDailyReportQuery(date));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetDailyReportResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.Admin.Settings.GetSettings;

public class GetSettingsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/settings", Handle);
  }

  private static async Task<Results<Ok<SettingsResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    [FromServices] IQueryHandler<GetSettingsQuery, SettingsResponse> handler)
  {
    var result = await handler.HandleAsync(new GetSettingsQuery());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<SettingsResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.Admin.Settings.UpdateSettings;

public class UpdateSettingsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/settings", Handle);
  }

  private static async Task<Results<Ok<SettingsResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    [FromBody] UpdateSettingsRequest request,
    [FromServices] ICommandHandler<UpdateSettingsCommand, SettingsResponse> handler)
  {
    var result = await handler.HandleAsync(new UpdateSettingsCommand(request));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<SettingsResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

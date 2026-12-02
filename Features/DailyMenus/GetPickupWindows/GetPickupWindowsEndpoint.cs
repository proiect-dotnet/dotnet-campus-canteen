using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.DailyMenus.GetPickupWindows;

public class GetPickupWindowsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{date}/pickup-windows", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<PickupWindowCapacityDto>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      DateOnly date,
      [FromServices] IQueryHandler<GetPickupWindowsQuery, IReadOnlyList<PickupWindowCapacityDto>> handler)
  {
    var result = await handler.HandleAsync(new GetPickupWindowsQuery(date));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<PickupWindowCapacityDto>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

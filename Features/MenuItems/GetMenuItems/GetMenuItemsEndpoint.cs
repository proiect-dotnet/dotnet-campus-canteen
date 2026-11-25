using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetMenuItemsResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      bool? onlyAvailable,
      [FromServices] IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetMenuItemsQuery(onlyAvailable));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetMenuItemsResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

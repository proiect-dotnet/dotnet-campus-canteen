using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public class GetMenuItemByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetMenuItemByIdResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] IQueryHandler<GetMenuItemByIdQuery, GetMenuItemByIdResponse> handler
      )
  {
    var result = await handler.HandleAsync(new GetMenuItemByIdQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetMenuItemByIdResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

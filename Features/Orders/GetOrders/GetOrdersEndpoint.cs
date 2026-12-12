using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.GetOrders;

public class GetOrdersEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetOrdersResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid? studentId,
      [FromServices] IQueryHandler<GetOrdersQuery, IReadOnlyList<GetOrdersResponse>> handler)
  {
    var result = await handler.HandleAsync(new GetOrdersQuery(studentId));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetOrdersResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

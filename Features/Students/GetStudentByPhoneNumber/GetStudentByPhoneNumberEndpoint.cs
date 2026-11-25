using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudentByPhoneNumber;

public class GetStudentByPhoneNumberEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/phonenumber/{phoneNumber}", Handle);
  }

  private static async Task<Results<Ok<GetStudentByPhoneNumberResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      string phoneNumber,
      [FromServices] IQueryHandler<GetStudentByPhoneNumberQuery, GetStudentByPhoneNumberResponse> handler
      )
  {
    var result = await handler.HandleAsync(new GetStudentByPhoneNumberQuery(phoneNumber));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetStudentByPhoneNumberResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

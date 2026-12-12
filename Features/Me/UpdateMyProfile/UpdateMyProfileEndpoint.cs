using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.UpdateMyProfile;

public class UpdateMyProfileEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/profile", Handle);
  }

  private static async Task<Results<Ok<UpdateMyProfileResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    ClaimsPrincipal user,
    UpdateMyProfileRequest request,
    ICommandHandler<UpdateMyProfileCommand, UpdateMyProfileResponse> handler)
  {
    var result = await handler.HandleAsync(new UpdateMyProfileCommand(
      user.GetUserId(),
      request.PhoneNumber,
      request.Allergies,
      request.CustomAllergies));

    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateMyProfileResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

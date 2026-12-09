using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.CreateMyProfile;

public class CreateMyProfileEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/profile", Handle);
  }

  private static async Task<Results<Created<CreateMyProfileResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      CreateMyProfileRequest request,
      ICommandHandler<CreateMyProfileCommand, CreateMyProfileResponse> handler)
  {
    var result = await handler.HandleAsync(new CreateMyProfileCommand(
      user.GetUserId(),
      user.GetFirstName() ?? request.FirstName ?? string.Empty,
      user.GetLastName() ?? request.LastName ?? string.Empty,
      request.PhoneNumber,
      request.Allergies,
      request.CustomAllergies));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateMyProfileResponse>>();
    }

    return TypedResults.Created("/api/v2/me", result.Value);
  }
}

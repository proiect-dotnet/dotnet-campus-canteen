using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.SubmitOrderFeedback;

public class SubmitOrderFeedbackEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/orders/{orderId:guid}/feedback", Handle);
  }

  private static async Task<Results<Created<SubmitOrderFeedbackResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    Guid orderId,
    SubmitOrderFeedbackRequest request,
    ClaimsPrincipal user,
    ICommandHandler<SubmitOrderFeedbackCommand, SubmitOrderFeedbackResponse> handler)
  {
    var result = await handler.HandleAsync(new SubmitOrderFeedbackCommand(
      user.GetUserId(),
      orderId,
      request.Score,
      request.Comment));

    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<SubmitOrderFeedbackResponse>>();
    }

    return TypedResults.Created($"/api/v2/me/orders/{orderId}/feedback", result.Value);
  }
}

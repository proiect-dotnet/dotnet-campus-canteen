using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Payments.FailPayment;

public class FailPaymentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/orders/{orderId:guid}/fail", Handle);
  }

  private static async Task<Results<Ok<FailPaymentResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid orderId,
      [FromServices] ICommandHandler<FailPaymentCommand, FailPaymentResponse> handler,
      [FromQuery] bool expired = false,
      [FromQuery] string? providerReference = null)
  {
    var result = await handler.HandleAsync(new FailPaymentCommand(orderId, expired, providerReference));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<FailPaymentResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

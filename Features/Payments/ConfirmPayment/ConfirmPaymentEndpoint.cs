using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Payments.ConfirmPayment;

public class ConfirmPaymentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/orders/{orderId:guid}/confirm", Handle);
  }

  private static async Task<Results<Ok<ConfirmPaymentResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid orderId,
      [FromServices] ICommandHandler<ConfirmPaymentCommand, ConfirmPaymentResponse> handler,
      [FromQuery] string? providerReference = null)
  {
    var result = await handler.HandleAsync(new ConfirmPaymentCommand(orderId, providerReference));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<ConfirmPaymentResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}

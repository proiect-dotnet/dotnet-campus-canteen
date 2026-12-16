using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public class CreateOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateOrderRequest request,
      [FromServices] ICommandHandler<CreateOrderCommand, CreateOrderResponse> handler)
  {
    var command = new CreateOrderCommand(request.StudentId, request.PickupWindow, request.Start, request.End, request.Lines, request.AcknowledgeAllergens, request.PaymentMethod, request.RewardCode);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateOrderResponse>>();
    }

    return TypedResults.Created($"/api/v1/orders/{result.Value.Id}", result.Value);
  }
}

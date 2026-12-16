using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.CreateMyOrder;

public class CreateMyOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/orders", Handle);
  }

  private static async Task<Results<Created<CreateOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      CreateMyOrderRequest request,
      ICommandHandler<CreateMyOrderCommand, CreateOrderResponse> handler)
  {
    var result = await handler.HandleAsync(new CreateMyOrderCommand(
      user.GetUserId(), request.PickupWindow, request.Start, request.End, request.Lines, request.AcknowledgeAllergens, request.PaymentMethod, request.RewardCode));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateOrderResponse>>();
    }

    return TypedResults.Created($"/api/v2/me/orders/{result.Value.Id}", result.Value);
  }
}

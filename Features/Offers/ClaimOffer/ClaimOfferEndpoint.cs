using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Me;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

public class ClaimOfferEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/offers/{offerId:guid}/claim", Handle);
  }

  // Claiming an offer now creates a real Order, so the response mirrors CreateOrderResponse: the
  // frontend drives the same payment screen for a card order (status + paymentClientSecret) and
  // goes straight to the order page for a cash order.
  private static async Task<Results<Created<CreateOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid offerId,
      ClaimsPrincipal user,
      ClaimOfferRequest? request,
      ICommandHandler<ClaimOfferCommand, CreateOrderResponse> handler)
  {
    var result = await handler.HandleAsync(new ClaimOfferCommand(
      user.GetUserId(),
      offerId,
      request?.AcknowledgeAllergens ?? false,
      request?.PaymentMethod ?? Domain.Orders.PaymentMethod.Cash));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateOrderResponse>>();
    }

    return TypedResults.Created($"/api/v2/me/orders/{result.Value.Id}", result.Value);
  }
}

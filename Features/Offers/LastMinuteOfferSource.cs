using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Offers;

/// <summary>
/// Derives offers from the NoShow orders already in the database. Nothing is written: the
/// offers exist only while their order is NoShow and the offer window is open, so processing
/// expired orders again can never create a second copy of an offer.
/// </summary>
public static class LastMinuteOfferSource
{
  public static async Task<IReadOnlyList<LastMinuteOffer>> GetAllOffersAsync(
    IOrderRepository orderRepo,
    LastMinuteOfferOptions options,
    TimeProvider timeProvider)
  {
    var noShowOrders = await orderRepo.GetByStatusesAsync([OrderStatus.NoShow]);
    return noShowOrders
      .SelectMany(order => LastMinuteOfferPolicy.CreateOffers(
        order,
        options.GetEffectiveDiscountPercent(),
        options.GetEffectiveDuration(),
        timeProvider.LocalTimeZone))
      .ToList()
      .AsReadOnly();
  }
}

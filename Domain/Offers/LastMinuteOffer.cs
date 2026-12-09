using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Offers;

/// <summary>
/// A discounted portion derived from one line of an uncollected (NoShow) order. It is never stored:
/// it is computed from the order on every read, so the existing NoShow flow stays untouched.
/// The offer id is the id of the source order line.
/// </summary>
public record LastMinuteOffer(
  Guid OfferId,
  Guid SourceOrderId,
  Guid OwnerStudentId,
  Guid MenuItemId,
  int Quantity,
  IReadOnlyList<Ingredient> RemovedIngredients,
  Price OriginalPrice,
  Price OfferPrice,
  DateTimeOffset AvailableFrom,
  DateTimeOffset ExpiresAt)
{
  public bool IsAvailableAt(DateTimeOffset now) => now >= AvailableFrom && now < ExpiresAt;
}

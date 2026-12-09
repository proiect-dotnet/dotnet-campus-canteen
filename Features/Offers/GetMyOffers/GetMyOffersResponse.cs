using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.Offers.GetMyOffers;

public record GetMyOffersResponse(
  Guid OfferId,
  Guid MenuItemId,
  string MenuItemName,
  string? ImgUrl,
  int Quantity,
  IReadOnlyList<Ingredient> RemovedIngredients,
  IReadOnlyCollection<Allergen> Allergens,
  decimal OriginalPrice,
  decimal OfferPrice,
  Currency Currency,
  int DiscountPercent,
  DateTimeOffset ExpiresAt);

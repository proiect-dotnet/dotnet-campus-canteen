namespace dotnet_campus_canteen.Features.PickupRecommendations.GetPickupRecommendation;

/// <summary>
/// <paramref name="MenuItemIds"/> is the cart: one entry per portion (repeat an id for quantity 2).
/// When empty, a single simple dish is assumed.
/// </summary>
public record GetPickupRecommendationQuery(DateOnly Date, IReadOnlyList<Guid> MenuItemIds);

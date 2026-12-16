namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// A redeemable reward: spend <see cref="CostPoints"/> to take <see cref="DiscountRon"/> off an
/// order's subtotal. RON is the canteen's canonical currency, so the discount is expressed in RON.
/// </summary>
public sealed record LoyaltyReward(string Code, long CostPoints, decimal DiscountRon);

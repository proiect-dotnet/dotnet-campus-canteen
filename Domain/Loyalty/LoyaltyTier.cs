namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// Loyalty tier determined solely by a student's <c>LifetimeEarnedPoints</c>. Tiers never
/// decrease: lifetime points only ever increase, so a student stays at the highest tier reached.
/// </summary>
public enum LoyaltyTier
{
  Bronze = 0,
  Silver = 1,
  Gold = 2,
}

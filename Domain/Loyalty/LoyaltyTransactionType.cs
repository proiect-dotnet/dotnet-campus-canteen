namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// The kind of an append-only loyalty ledger entry. <see cref="Earned"/> credits points on
/// pickup, <see cref="Redeemed"/> debits them at checkout, <see cref="Refunded"/> credits them
/// back when a redeemed order is cancelled before the cutoff.
/// </summary>
public enum LoyaltyTransactionType
{
  Earned = 0,
  Redeemed = 1,
  Refunded = 2,
}

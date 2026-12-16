namespace dotnet_campus_canteen.Domain.Orders;

/// <summary>
/// How an order is paid for. A <see cref="Cash"/> order is placed immediately; a
/// <see cref="Card"/> order starts in <see cref="OrderStatus.AwaitingPayment"/> and only
/// becomes <see cref="OrderStatus.Placed"/> once payment is confirmed.
/// </summary>
public enum PaymentMethod
{
  Cash,
  Card
}

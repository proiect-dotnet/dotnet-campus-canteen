namespace dotnet_campus_canteen.Domain.Orders;

public enum OrderStatus
{
  Placed,
  Cooking,
  Ready,
  Cancelled,
  PickedUp,
  NoShow,
  AlmostReady,
  // Appended for safety so existing persisted ordinals don't shift. Status is stored as a
  // string via HasConversion<string>(), so position does not affect persistence either way.
  // A card order starts here and becomes Placed only once payment is confirmed.
  AwaitingPayment
}

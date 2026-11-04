namespace dotnet_campus_canteen.Domain.Orders;

public enum OrderStatus
{
  Placed,
  Cooking,
  Ready,
  Cancelled,
  PickedUp,
  NoShow,
  AlmostReady
}

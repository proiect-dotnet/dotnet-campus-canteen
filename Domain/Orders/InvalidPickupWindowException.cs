namespace dotnet_campus_canteen.Domain.Orders;

public class InvalidPickupWindowException : Exception
{
  public InvalidPickupWindowException()
  {
  }

  public InvalidPickupWindowException(string? message) : base(message)
  {
  }

  public InvalidPickupWindowException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

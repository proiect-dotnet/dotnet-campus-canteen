namespace dotnet_campus_canteen.Domain.Orders;

public class InvalidOrderLineQuantityException : Exception
{
  public InvalidOrderLineQuantityException()
  {
  }

  public InvalidOrderLineQuantityException(string? message) : base(message)
  {
  }

  public InvalidOrderLineQuantityException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

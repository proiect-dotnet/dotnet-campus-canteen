namespace dotnet_campus_canteen.Domain.MenuItems;

public class InvalidMenuItemPriceException : ArgumentOutOfRangeException
{
  public InvalidMenuItemPriceException()
  {
  }

  public InvalidMenuItemPriceException(string? message) : base(null, message)
  {
  }

  public InvalidMenuItemPriceException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

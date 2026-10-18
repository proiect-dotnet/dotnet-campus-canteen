namespace dotnet_campus_canteen.Domain.MenuItems;

public class InvalidMenuItemPriceException : Exception
{
  public InvalidMenuItemPriceException()
  {
  }

  public InvalidMenuItemPriceException(string? message) : base(message)
  {
  }

  public InvalidMenuItemPriceException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

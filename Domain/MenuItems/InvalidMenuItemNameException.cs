namespace dotnet_campus_canteen.Domain.MenuItems;

public class InvalidMenuItemNameException : Exception
{
  public InvalidMenuItemNameException()
  {
  }

  public InvalidMenuItemNameException(string? message) : base(message)
  {
  }

  public InvalidMenuItemNameException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

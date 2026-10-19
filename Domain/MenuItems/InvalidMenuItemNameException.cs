namespace dotnet_campus_canteen.Domain.MenuItems;

public class InvalidMenuItemNameException : ArgumentException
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

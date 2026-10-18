namespace dotnet_campus_canteen.Domain.MenuItems;

public class InvalidMenuItemImgUrlException : Exception
{
  public InvalidMenuItemImgUrlException()
  {
  }

  public InvalidMenuItemImgUrlException(string? message) : base(message)
  {
  }

  public InvalidMenuItemImgUrlException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

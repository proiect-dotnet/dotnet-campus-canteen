namespace dotnet_campus_canteen.Domain.DailyMenus;

public class DuplicateMenuItemException : Exception
{
  public DuplicateMenuItemException()
  {
  }

  public DuplicateMenuItemException(string? message) : base(message)
  {
  }

  public DuplicateMenuItemException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

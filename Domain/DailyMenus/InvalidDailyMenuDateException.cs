namespace dotnet_campus_canteen.Domain.DailyMenus;

public class InvalidDailyMenuDateException : Exception
{
  public InvalidDailyMenuDateException()
  {
  }

  public InvalidDailyMenuDateException(string? message) : base(message)
  {
  }

  public InvalidDailyMenuDateException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

namespace dotnet_campus_canteen.Domain.Students;

public class InvalidStudentNameException : Exception
{
  public InvalidStudentNameException()
  {
  }

  public InvalidStudentNameException(string? message) : base(message)
  {
  }

  public InvalidStudentNameException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

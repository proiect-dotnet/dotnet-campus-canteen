namespace dotnet_campus_canteen.Domain.Students;

public class InvalidStudentPhoneNumberException : Exception
{
  public InvalidStudentPhoneNumberException()
  {
  }

  public InvalidStudentPhoneNumberException(string? message) : base(message)
  {
  }

  public InvalidStudentPhoneNumberException(string? message, Exception? innerException) : base(message, innerException)
  {
  }
}

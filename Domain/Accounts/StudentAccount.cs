using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Accounts;

/// <summary>
/// Links an identity-provider account (the Keycloak "sub" claim) to exactly one Student.
/// One account has at most one student profile and one student profile belongs to at most one account.
/// </summary>
public class StudentAccount
{
  public const int MaxUserIdLength = 64;

  public string UserId { get; private set; } = string.Empty;
  public Guid StudentId { get; private set; }

  private StudentAccount()
  {
  }

  public static Result<StudentAccount> Create(string? userId, Guid studentId)
  {
    if (string.IsNullOrWhiteSpace(userId) || userId.Length > MaxUserIdLength)
    {
      return Result.Failure<StudentAccount>(new Error("InvalidUserId", "The account identifier is missing or too long"));
    }

    if (studentId == Guid.Empty)
    {
      return Result.Failure<StudentAccount>(new Error("InvalidStudentId", "Student ID cannot be empty"));
    }

    return Result.Success(new StudentAccount { UserId = userId, StudentId = studentId });
  }
}

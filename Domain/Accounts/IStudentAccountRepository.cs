using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Accounts;

public interface IStudentAccountRepository
{
  Task<StudentAccount?> GetByUserIdAsync(string userId);
  Task<Result> AddAsync(StudentAccount account);
}

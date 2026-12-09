using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteStudentAccountRepository : IStudentAccountRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqliteStudentAccountRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<StudentAccount?> GetByUserIdAsync(string userId)
  {
    return await _context.Set<StudentAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId);
  }

  public async Task<Result> AddAsync(StudentAccount account)
  {
    try
    {
      var accounts = _context.Set<StudentAccount>();
      if (await accounts.AnyAsync(a => a.UserId == account.UserId))
      {
        return Result.Failure(new Error("StudentAccountAlreadyExists", "This account already has a student profile"));
      }

      if (await accounts.AnyAsync(a => a.StudentId == account.StudentId))
      {
        return Result.Failure(new Error("StudentAccountAlreadyExists", $"Student with ID {account.StudentId} is already linked to an account"));
      }

      await accounts.AddAsync(account);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("StudentAccountConflict", "The student account was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}

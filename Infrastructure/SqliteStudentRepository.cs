using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Infrastructure.Encryption;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteStudentRepository : IStudentRepository
{
  private readonly CampusCanteenDbContext _context;
  private readonly IEncryptionService _encryptionService;

  public SqliteStudentRepository(CampusCanteenDbContext context)
    : this(context, AesEncryptionService.Instance)
  {
  }

  public SqliteStudentRepository(CampusCanteenDbContext context, IEncryptionService encryptionService)
  {
    _context = context;
    _encryptionService = encryptionService;
  }

  public async Task<Result> AddAsync(Student student)
  {
    try
    {
      var exists = await _context.Students.AnyAsync(s => s.Id == student.Id);
      if (exists)
      {
        return Result.Failure(new Error("StudentAlreadyExists", $"Student with ID {student.Id} already exists"));
      }

      await _context.Students.AddAsync(student);
      _context.Entry(student).Property("PhoneNumberHash").CurrentValue = _encryptionService.ComputePhoneHash(student.PhoneNumber);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("StudentConflict", "The student was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<Result> DeleteAsync(Guid id)
  {
    try
    {
      var student = await _context.Students.FindAsync(id);
      if (student is null)
      {
        return Result.Failure(new Error("StudentNotFound", $"Student with ID {id} was not found"));
      }

      _context.Students.Remove(student);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("StudentConflict", "The student was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<bool> ExistsAsync(Guid id)
  {
    return await _context.Students.AsNoTracking().AnyAsync(s => s.Id == id);
  }

  public async Task<IReadOnlyList<Student>> GetAllAsync()
  {
    var students = await _context.Students.AsNoTracking().ToListAsync();
    return students.AsReadOnly();
  }

  public async Task<Student?> GetByIdAsync(Guid id)
  {
    return await _context.Students.FindAsync(id);
  }

  public async Task<IReadOnlyList<Student>> GetByLastNameAsync(string lastName)
  {
    var students = await _context.Students
      .AsNoTracking()
      .Where(s => s.LastName == lastName)
      .ToListAsync();
    return students.AsReadOnly();
  }

  public async Task<Student?> GetByPhoneNumberAsync(string phoneNumber)
  {
    var hash = _encryptionService.ComputePhoneHash(phoneNumber);
    return await _context.Students
      .AsNoTracking()
      .FirstOrDefaultAsync(s => EF.Property<string>(s, "PhoneNumberHash") == hash);
  }

  public async Task<Result> UpdateAsync(Student student)
  {
    try
    {
      var entry = _context.Entry(student);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.Students.AnyAsync(s => s.Id == student.Id);
        if (!exists)
        {
          return Result.Failure(new Error("StudentNotFound", $"Student with ID {student.Id} was not found"));
        }

        _context.Students.Update(student);
      }

      _context.Entry(student).Property("PhoneNumberHash").CurrentValue = _encryptionService.ComputePhoneHash(student.PhoneNumber);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("StudentConflict", "The student was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}

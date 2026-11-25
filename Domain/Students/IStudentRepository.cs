using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Students;

public interface IStudentRepository
{
  Task<Result> AddAsync(Student student);
  Task<bool> ExistsAsync(Guid id);
  Task<Student?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<Student>> GetByLastNameAsync(string lastName);
  Task<Student?> GetByPhoneNumberAsync(string phoneNumber);
  Task<IReadOnlyList<Student>> GetAllAsync();
  Task<Result> UpdateAsync(Student student);
  Task<Result> DeleteAsync(Guid id);
}

namespace dotnet_campus_canteen.Domain.Students;

public interface IStudentRepository
{
  Task AddAsync(Student student);
  Task<Student?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<Student>> GetAllAsync();
  Task<bool> UpdateAsync(Student student);
  Task<bool> DeleteAsync(Guid id);
}

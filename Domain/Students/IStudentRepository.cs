namespace dotnet_campus_canteen.Domain.Students;

public interface IStudentRepository
{
  void Add(Student student);
  Student? GetById(Guid id);
  IReadOnlyList<Student> GetAll();
  bool Update(Student student);
  bool Delete(Guid id);
}

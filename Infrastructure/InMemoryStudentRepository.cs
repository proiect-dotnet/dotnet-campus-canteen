using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.Students;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryStudentRepository : IStudentRepository
{
  private readonly ConcurrentDictionary<Guid, Student> _store = new();

  public void Add(Student student)
  {
    if (!_store.TryAdd(student.Id, student))
    {
      throw new InvalidOperationException($"Student with ID {student.Id} already exists");
    }
  }

  public bool Delete(Guid id)
  {
    return _store.TryRemove(id, out _);
  }

  public IReadOnlyList<Student> GetAll()
  {
    return _store.Values.ToList().AsReadOnly();
  }

  public Student? GetById(Guid id)
  {
    _store.TryGetValue(id, out var student);
    return student;
  }

  public bool Update(Student student)
  {
    if (!_store.ContainsKey(student.Id))
    {
      return false;
    }

    _store[student.Id] = student;
    return true;
  }
}

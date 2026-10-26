using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.Students;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryStudentRepository : IStudentRepository
{
  private readonly ConcurrentDictionary<Guid, Student> _store = new();

  public Task AddAsync(Student student)
  {
    if (!_store.TryAdd(student.Id, student))
    {
      throw new InvalidOperationException($"Student with ID {student.Id} already exists");
    }

    return Task.CompletedTask;
  }

  public Task<bool> DeleteAsync(Guid id)
  {
    return Task.FromResult(_store.TryRemove(id, out _));
  }

  public Task<IReadOnlyList<Student>> GetAllAsync()
  {
    return Task.FromResult<IReadOnlyList<Student>>(_store.Values.ToList().AsReadOnly());
  }

  public Task<Student?> GetByIdAsync(Guid id)
  {
    _store.TryGetValue(id, out var student);
    return Task.FromResult(student);
  }

  public Task<bool> UpdateAsync(Student student)
  {
    if (!_store.ContainsKey(student.Id))
    {
      return Task.FromResult(false);
    }

    _store[student.Id] = student;
    return Task.FromResult(true);
  }
}

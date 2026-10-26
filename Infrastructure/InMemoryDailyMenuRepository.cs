using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.DailyMenus;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryDailyMenuRepository : IDailyMenuRepository
{
  private readonly ConcurrentDictionary<Guid, DailyMenu> _store = new();

  public Task AddAsync(DailyMenu item)
  {
    if (!_store.TryAdd(item.Id, item))
    {
      throw new InvalidOperationException($"MenuItem with ID {item.Id} already exists");
    }

    return Task.CompletedTask;
  }

  public Task<bool> DeleteAsync(Guid id)
  {
    return Task.FromResult(_store.TryRemove(id, out _));
  }

  public Task<IReadOnlyList<DailyMenu>> GetAllAsync()
  {
    return Task.FromResult<IReadOnlyList<DailyMenu>>(_store.Values.ToList().AsReadOnly());
  }

  public Task<DailyMenu?> GetByIdAsync(Guid id)
  {
    _store.TryGetValue(id, out var item);
    return Task.FromResult(item);
  }

  public Task<bool> UpdateAsync(DailyMenu item)
  {
    if (!_store.ContainsKey(item.Id))
    {
      return Task.FromResult(false);
    }

    _store[item.Id] = item;
    return Task.FromResult(true);
  }
}

using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryMenuItemRepository : IMenuItemRepository
{
  private readonly ConcurrentDictionary<Guid, MenuItem> _store = new();

  public Task AddAsync(MenuItem item)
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

  public Task<IReadOnlyList<MenuItem>> GetAllAsync()
  {
    return Task.FromResult<IReadOnlyList<MenuItem>>(_store.Values.ToList().AsReadOnly());
  }

  public Task<MenuItem?> GetByIdAsync(Guid id)
  {
    _store.TryGetValue(id, out var item);
    return Task.FromResult(item);
  }

  public Task<bool> UpdateAsync(MenuItem item)
  {
    if (!_store.ContainsKey(item.Id))
    {
      return Task.FromResult(false);
    }

    _store[item.Id] = item;
    return Task.FromResult(true);
  }
}

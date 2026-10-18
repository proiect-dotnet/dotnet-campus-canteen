using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryMenuItemRepository : IMenuItemRepository
{
  private readonly ConcurrentDictionary<Guid, MenuItem> _store = new();
  public void Add(MenuItem item)
  {
    if (!_store.TryAdd(item.Id, item))
    {
      throw new InvalidOperationException($"MenuItem with ID {item.Id} already exists");
    }
  }

  public bool Delete(Guid id)
  {
    return _store.TryRemove(id, out _);
  }

  public IReadOnlyList<MenuItem> GetAll()
  {
    return _store.Values.ToList().AsReadOnly();
  }

  public MenuItem? GetById(Guid id)
  {
    _store.TryGetValue(id, out var item);
    return item;
  }

  public bool Update(MenuItem item)
  {
    if (!_store.ContainsKey(item.Id))
    {
      return false;
    }

    _store[item.Id] = item;
    return true;
  }
}

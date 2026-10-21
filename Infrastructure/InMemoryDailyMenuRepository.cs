using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.DailyMenus;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryDailyMenuRepository : IDailyMenuRepository

{
  private readonly ConcurrentDictionary<Guid, DailyMenu> _store = new();
  public void Add(DailyMenu item)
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

  public IReadOnlyList<DailyMenu> GetAll()
  {
    return _store.Values.ToList().AsReadOnly();
  }

  public DailyMenu? GetById(Guid id)
  {
    _store.TryGetValue(id, out var item);
    return item;
  }

  public bool Update(DailyMenu item)
  {
    if (!_store.ContainsKey(item.Id))
    {
      return false;
    }

    _store[item.Id] = item;
    return true;
  }
}

using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryOrderRepository : IOrderRepository
{
  private readonly ConcurrentDictionary<Guid, Order> _store = new();

  public void Add(Order order)
  {
    if (!_store.TryAdd(order.Id, order))
    {
      throw new InvalidOperationException($"Order with ID {order.Id} already exists");
    }
  }

  public bool Delete(Guid id)
  {
    return _store.TryRemove(id, out _);
  }

  public IReadOnlyList<Order> GetAll()
  {
    return _store.Values.ToList().AsReadOnly();
  }

  public Order? GetById(Guid id)
  {
    _store.TryGetValue(id, out var order);
    return order;
  }

  public bool Update(Order order)
  {
    if (!_store.ContainsKey(order.Id))
    {
      return false;
    }

    _store[order.Id] = order;
    return true;
  }
}

using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryOrderRepository : IOrderRepository
{
  private readonly ConcurrentDictionary<Guid, Order> _store = new();

  public Task AddAsync(Order order)
  {
    if (!_store.TryAdd(order.Id, order))
    {
      throw new InvalidOperationException($"Order with ID {order.Id} already exists");
    }

    return Task.CompletedTask;
  }

  public Task<bool> DeleteAsync(Guid id)
  {
    return Task.FromResult(_store.TryRemove(id, out _));
  }

  public Task<IReadOnlyList<Order>> GetAllAsync()
  {
    return Task.FromResult<IReadOnlyList<Order>>(_store.Values.ToList().AsReadOnly());
  }

  public Task<Order?> GetByIdAsync(Guid id)
  {
    _store.TryGetValue(id, out var order);
    return Task.FromResult(order);
  }

  public Task<bool> UpdateAsync(Order order)
  {
    if (!_store.ContainsKey(order.Id))
    {
      return Task.FromResult(false);
    }

    _store[order.Id] = order;
    return Task.FromResult(true);
  }
}

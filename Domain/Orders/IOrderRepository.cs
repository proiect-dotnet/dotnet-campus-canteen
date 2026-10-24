namespace dotnet_campus_canteen.Domain.Orders;

public interface IOrderRepository
{
  Task AddAsync(Order order);
  Task<Order?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<Order>> GetAllAsync();
  Task<bool> UpdateAsync(Order order);
  Task<bool> DeleteAsync(Guid id);
}

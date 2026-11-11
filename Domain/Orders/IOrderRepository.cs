using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Orders;

public interface IOrderRepository
{
  Task<Result> AddAsync(Order order);
  Task<Order?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<Order>> GetByStudentIdAsync(Guid studentId);
  Task<IReadOnlyList<Order>> GetAllAsync();
  Task<IReadOnlyList<Order>> GetByStatusesAsync(IReadOnlyCollection<OrderStatus> statuses);
  Task<Result> UpdateAsync(Order order);
  Task<Result> DeleteAsync(Guid id);
}

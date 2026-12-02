using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Orders;

public interface IOrderRepository
{
  Task<Result> AddAsync(Order order);
  Task<Order?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<Order>> GetByStudentIdAsync(Guid studentId);
  Task<IReadOnlyList<Order>> GetAllAsync();
  Task<IReadOnlyList<Order>> GetByStatusesAsync(IReadOnlyCollection<OrderStatus> statuses);
  async Task<IReadOnlyList<Order>> GetActiveByPickupDateRangeAsync(DateTime fromInclusive, DateTime toExclusive)
  {
    var orders = await GetAllAsync();
    return orders
      .Where(o => o.Status != OrderStatus.Cancelled
                  && o.PickupWindow.Start >= fromInclusive
                  && o.PickupWindow.Start < toExclusive)
      .ToList()
      .AsReadOnly();
  }
  Task<Result> UpdateAsync(Order order);
  Task<Result> DeleteAsync(Guid id);
}

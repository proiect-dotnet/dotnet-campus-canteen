using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Orders;

public interface IOrderFeedbackRepository
{
  Task<Result> AddAsync(OrderFeedback feedback);
  Task<OrderFeedback?> GetByOrderIdAsync(Guid orderId);
  Task<IReadOnlyList<OrderFeedback>> GetByOrderIdsAsync(IReadOnlyCollection<Guid> orderIds);
  Task<IReadOnlyList<OrderFeedback>> GetAllAsync();
  Task<IReadOnlyList<OrderFeedback>> GetRecentAsync(int limit);
}

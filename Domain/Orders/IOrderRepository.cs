namespace dotnet_campus_canteen.Domain.Orders;

public interface IOrderRepository
{
  void Add(Order order);
  Order? GetById(Guid id);
  IReadOnlyList<Order> GetAll();
  bool Update(Order order);
  bool Delete(Guid id);
}

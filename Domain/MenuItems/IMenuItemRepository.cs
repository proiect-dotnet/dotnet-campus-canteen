namespace dotnet_campus_canteen.Domain.MenuItems;

public interface IMenuItemRepository
{
  void Add(MenuItem item);
  MenuItem? GetById(Guid id);
  IReadOnlyList<MenuItem> GetAll();
  bool Update(MenuItem item);
  bool Delete(Guid id);
}

namespace dotnet_campus_canteen.Domain.MenuItems;

public interface IMenuItemRepository
{
  Task AddAsync(MenuItem item);
  Task<MenuItem?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<MenuItem>> GetAllAsync();
  Task<bool> UpdateAsync(MenuItem item);
  Task<bool> DeleteAsync(Guid id);
}

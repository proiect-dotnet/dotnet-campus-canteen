using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.MenuItems;

public interface IMenuItemRepository
{
  Task<Result> AddAsync(MenuItem item);
  Task<MenuItem?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<MenuItem>> GetAllAsync();
  Task<IReadOnlyList<MenuItem>> GetByIdsAsync(IReadOnlyCollection<Guid> ids);
  Task<Result> UpdateAsync(MenuItem item);
  Task<Result> DeleteAsync(Guid id);
}

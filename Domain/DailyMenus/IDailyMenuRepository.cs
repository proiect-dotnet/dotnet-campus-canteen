using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.DailyMenus;

public interface IDailyMenuRepository
{
  Task<Result> AddAsync(DailyMenu item);
  Task<DailyMenu?> GetByIdAsync(Guid id);
  Task<DailyMenu?> GetByDateAsync(DateOnly date);
  Task<IReadOnlyList<DailyMenu>> GetAllAsync();
  Task<Result> UpdateAsync(DailyMenu item);
  Task<Result> DeleteAsync(Guid id);
}

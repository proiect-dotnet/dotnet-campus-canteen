namespace dotnet_campus_canteen.Domain.DailyMenus;

public interface IDailyMenuRepository
{
  Task AddAsync(DailyMenu item);
  Task<DailyMenu?> GetByIdAsync(Guid id);
  Task<IReadOnlyList<DailyMenu>> GetAllAsync();
  Task<bool> UpdateAsync(DailyMenu item);
  Task<bool> DeleteAsync(Guid id);
}

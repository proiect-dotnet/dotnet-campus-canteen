using dotnet_campus_canteen.Domain.DailyMenus;

namespace dotnet_campus_canteen.Infrastructure;

public interface IDailyMenuRepository
{
  void Add(DailyMenu item);
  DailyMenu? GetById(Guid id);
  IReadOnlyList<DailyMenu> GetAll();
  bool Update(DailyMenu item);
  bool Delete(Guid id);
}

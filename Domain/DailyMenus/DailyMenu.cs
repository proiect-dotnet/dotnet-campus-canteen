namespace dotnet_campus_canteen.Domain.DailyMenus;

public class DailyMenu
{
  public Guid Id { get; init; }

  public DateOnly MenuDate { get; private set; }

  private readonly List<Guid> _menuItemIds = [];

  public IReadOnlyList<Guid> MenuItemIds => _menuItemIds.AsReadOnly();

  public DailyMenu(Guid id, DateOnly menuDate)
  {
    Id = id;
    SetMenuDate(menuDate);
  }

  public void AddMenuItem(Guid menuItemId)
  {
    if (_menuItemIds.Contains(menuItemId))
    {
      throw new DuplicateMenuItemException($"Can't add MenuItem to DailyMenu because it already exists | MenuItem Id: {menuItemId}");
    }

    _menuItemIds.Add(menuItemId);
  }

  public void RemoveMenuItem(Guid menuItemId)
  {
    if (!_menuItemIds.Contains(menuItemId))
    {
      throw new MenuItemNotFoundException($"Can't remove MenuItem from DailyMenu because it was not found | MenuItem Id: {menuItemId}");
    }

    _menuItemIds.Remove(menuItemId);
  }

  public void SetMenuDate(DateOnly newDate)
  {
    DateOnly today = DateOnly.FromDateTime(DateTime.Now);
    if (newDate < today)
    {
      throw new InvalidDailyMenuDateException($"Can't set DailyMenu.MenuDate to a past date | Provided Date: {newDate}");
    }

    MenuDate = newDate;
  }

}

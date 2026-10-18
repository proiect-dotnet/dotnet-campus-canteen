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

  public bool AddMenuItem(Guid menuItemId)
  {
    if (_menuItemIds.Contains(menuItemId))
    {
      return false;
    }

    _menuItemIds.Add(menuItemId);

    return true;
  }

  public bool RemoveMenuItem(Guid menuItemId)
  {
    if (!_menuItemIds.Contains(menuItemId))
    {
      return false;
    }

    _menuItemIds.Remove(menuItemId);

    return true;
  }

  public bool SetMenuDate(DateOnly newDate)
  {
    DateOnly today = DateOnly.FromDateTime(DateTime.Now);
    if (newDate < today)
    {
      return false;
    }

    MenuDate = newDate;

    return true;
  }

}

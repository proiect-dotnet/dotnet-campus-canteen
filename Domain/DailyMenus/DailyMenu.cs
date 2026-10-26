using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.DailyMenus;

public class DailyMenu
{
  public Guid Id { get; init; }

  public DateOnly MenuDate { get; private set; }

  private readonly List<Guid> _menuItemIds = [];

  public IReadOnlyList<Guid> MenuItemIds => _menuItemIds.AsReadOnly();

  private DailyMenu(Guid id, DateOnly menuDate)
  {
    Id = id;
    MenuDate = menuDate;
  }

  public static Result<DailyMenu> Create(Guid id, DateOnly menuDate)
  {
    var validation = ValidateMenuDate(menuDate);
    if (validation.IsFailure)
    {
      return Result.Failure<DailyMenu>(validation.Error!);
    }

    return Result.Success(new DailyMenu(id, menuDate));
  }

  public Result AddMenuItem(Guid menuItemId)
  {
    if (_menuItemIds.Contains(menuItemId))
    {
      return Result.Failure(new Error("DuplicateMenuItem", $"Can't add MenuItem to DailyMenu because it already exists | MenuItem Id: {menuItemId}"));
    }

    _menuItemIds.Add(menuItemId);
    return Result.Success();
  }

  public Result RemoveMenuItem(Guid menuItemId)
  {
    if (!_menuItemIds.Contains(menuItemId))
    {
      return Result.Failure(new Error("MenuItemNotFound", $"Can't remove MenuItem from DailyMenu because it was not found | MenuItem Id: {menuItemId}"));
    }

    _menuItemIds.Remove(menuItemId);
    return Result.Success();
  }

  public Result SetMenuDate(DateOnly newDate)
  {
    var validation = ValidateMenuDate(newDate);
    if (validation.IsFailure)
    {
      return validation;
    }

    MenuDate = newDate;
    return Result.Success();
  }

  public static Result ValidateMenuDate(DateOnly newDate)
  {
    DateOnly today = DateOnly.FromDateTime(DateTime.Now);
    if (newDate < today)
    {
      return Result.Failure(new Error("InvalidDailyMenuDate", $"Can't set DailyMenu.MenuDate to a past date | Provided Date: {newDate}"));
    }

    return Result.Success();
  }
}

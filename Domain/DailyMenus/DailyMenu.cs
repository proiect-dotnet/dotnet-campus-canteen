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

  public static Result<DailyMenu> Create(Guid id, DateOnly menuDate, DateOnly today)
  {
    var validation = ValidateMenuDate(menuDate, today);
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

  public Result SetMenuDate(DateOnly newDate, DateOnly today)
  {
    var validation = ValidateMenuDate(newDate, today);
    if (validation.IsFailure)
    {
      return validation;
    }

    MenuDate = newDate;
    return Result.Success();
  }

  /// <summary>
  /// Rejects a menu date earlier than <paramref name="today"/>. The caller supplies
  /// "today" (from the injected <see cref="TimeProvider"/>) so this stays free of any
  /// ambient clock: the domain never reads <c>DateTime.Now</c>, which would be the
  /// server's local time and drift from the rest of the app on a UTC host.
  /// </summary>
  public static Result ValidateMenuDate(DateOnly newDate, DateOnly today)
  {
    if (newDate < today)
    {
      return Result.Failure(new Error("InvalidDailyMenuDate", $"Can't set DailyMenu.MenuDate to a past date | Provided Date: {newDate}"));
    }

    return Result.Success();
  }
}

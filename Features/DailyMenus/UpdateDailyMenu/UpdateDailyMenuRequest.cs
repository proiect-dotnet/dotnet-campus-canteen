namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public record UpdateDailyMenuRequest
{
  public DateOnly MenuDate { get; init; }

  public DateOnly Date
  {
    get => MenuDate;
    init => MenuDate = value;
  }

  public UpdateDailyMenuRequest() { }

  public UpdateDailyMenuRequest(DateOnly menuDate)
  {
    MenuDate = menuDate;
  }
}

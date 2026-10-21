using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public class UpdateDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static Results<Ok<UpdateDailyMenuResponse>, NotFound, BadRequest<string>> Handle(
      Guid id,
      UpdateDailyMenuRequest request,
      IDailyMenuRepository repo,
      ILogger<UpdateDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Updating DailyMenu with ID {Id}", id);
    var dailyMenu = repo.GetById(id);
    if (dailyMenu is null)
    {
      logger.LogWarning("DailyMenu with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    try
    {
      var dateToSet = request.MenuDate != default ? request.MenuDate : request.Date;
      dailyMenu.SetMenuDate(dateToSet);

      repo.Update(dailyMenu);
      logger.LogInformation("Successfully updated DailyMenu with ID {Id}", id);

      var response = new UpdateDailyMenuResponse(dailyMenu.Id, dailyMenu.MenuDate, dailyMenu.MenuItemIds);
      return TypedResults.Ok(response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to update DailyMenu with ID {Id} due to validation error: {Message}", id, ex.Message);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}

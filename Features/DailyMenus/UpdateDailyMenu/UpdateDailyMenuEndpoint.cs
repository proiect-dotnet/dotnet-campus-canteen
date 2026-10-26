using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public class UpdateDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateDailyMenuResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateDailyMenuRequest request,
      IDailyMenuRepository repo,
      ILogger<UpdateDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Updating DailyMenu with ID {Id}", id);
    var dailyMenu = await repo.GetByIdAsync(id);
    if (dailyMenu is null)
    {
      logger.LogWarning("DailyMenu with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    var dateToSet = request.MenuDate != default ? request.MenuDate : request.Date;
    var result = dailyMenu.SetMenuDate(dateToSet);
    if (result.IsFailure)
    {
      logger.LogWarning("Failed to update DailyMenu with ID {Id} due to validation error: {Message}", id, result.Error!.Message);
      return TypedResults.BadRequest(result.Error!.Message);
    }

    var updateRepoResult = await repo.UpdateAsync(dailyMenu);
    if (updateRepoResult.IsFailure)
    {
      logger.LogWarning("Failed to update DailyMenu with ID {Id} in database: {Message}", id, updateRepoResult.Error!.Message);
      return TypedResults.BadRequest(updateRepoResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated DailyMenu with ID {Id}", id);

    var response = new UpdateDailyMenuResponse(dailyMenu.Id, dailyMenu.MenuDate, dailyMenu.MenuItemIds);
    return TypedResults.Ok(response);
  }
}

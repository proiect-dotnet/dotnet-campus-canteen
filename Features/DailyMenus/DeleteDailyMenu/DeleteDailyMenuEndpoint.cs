using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;

public class DeleteDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound>> Handle(
      Guid id,
      IDailyMenuRepository repo,
      ILogger<DeleteDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Deleting DailyMenu with ID {Id}", id);
    var deleteResult = await repo.DeleteAsync(id);
    if (deleteResult.IsFailure)
    {
      logger.LogWarning("DailyMenu with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    logger.LogInformation("Successfully deleted DailyMenu with ID {Id}", id);
    return TypedResults.NoContent();
  }
}

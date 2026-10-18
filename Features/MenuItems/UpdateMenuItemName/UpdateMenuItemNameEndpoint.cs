using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;

public class UpdateMenuItemNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/name", Handle);
  }

  private static Results<Ok<UpdateMenuItemNameResponse>, NotFound, BadRequest<string>> Handle(
      Guid id,
      UpdateMenuItemNameRequest request,
      IMenuItemRepository repo,
      ILogger<UpdateMenuItemNameEndpoint> logger
      )
  {
    logger.LogInformation("Updating Name for MenuItem with ID {Id}", id);
    var item = repo.GetById(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    try
    {
      item.SetName(request.Name);
      repo.Update(item);
      logger.LogInformation("Successfully updated Name for MenuItem with ID {Id}", id);
      var response = new UpdateMenuItemNameResponse(item.Id, item.Name);
      return TypedResults.Ok(response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to update Name for MenuItem with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}

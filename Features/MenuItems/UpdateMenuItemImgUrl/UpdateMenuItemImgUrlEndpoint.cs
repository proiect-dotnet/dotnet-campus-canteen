using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;

public class UpdateMenuItemImgUrlEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/imgurl", Handle);
  }

  private static Results<Ok<UpdateMenuItemImgUrlResponse>, NotFound, BadRequest<string>> Handle(
      Guid id,
      UpdateMenuItemImgUrlRequest request,
      IMenuItemRepository repo,
      ILogger<UpdateMenuItemImgUrlEndpoint> logger
      )
  {
    logger.LogInformation("Updating ImgUrl for MenuItem with ID {Id}", id);
    var item = repo.GetById(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    try
    {
      item.SetImgUrl(request.ImgUrl);
      repo.Update(item);
      logger.LogInformation("Successfully updated ImgUrl for MenuItem with ID {Id}", id);
      var response = new UpdateMenuItemImgUrlResponse(item.Id, item.ImgUrl);
      return TypedResults.Ok(response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to update ImgUrl for MenuItem with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}

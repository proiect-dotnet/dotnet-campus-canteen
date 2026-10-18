using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public class UpdateMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static Results<Ok<UpdateMenuItemResponse>, NotFound, BadRequest<string>> Handle(
      Guid id,
      UpdateMenuItemRequest request,
      IMenuItemRepository repo,
      ILogger<UpdateMenuItemEndpoint> logger
      )
  {
    logger.LogInformation("Updating MenuItem with ID {Id}", id);
    var item = repo.GetById(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    try
    {
      var price = new Price(request.Price, request.Currency);
      item.SetPrice(price);
      item.SetName(request.Name);
      item.SetImgUrl(request.ImgUrl);
      repo.Update(item);
      logger.LogInformation("Successfully updated MenuItem with ID {Id}", id);
      var response = new UpdateMenuItemResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl);
      return TypedResults.Ok(response);
    }
    catch (Exception ex)
    {
      logger.LogWarning("Failed to update MenuItem with ID {Id} due to validation error", id);
      return TypedResults.BadRequest(ex.Message);
    }
  }
}

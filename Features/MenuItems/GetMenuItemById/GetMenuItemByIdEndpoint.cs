using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItemById;

public class GetMenuItemByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetMenuItemByIdResponse>, NotFound>> Handle(
      Guid id,
      IMenuItemRepository repo,
      ILogger<GetMenuItemByIdEndpoint> logger
      )
  {
    logger.LogInformation("Fetching MenuItem with ID {Id}", id);
    var item = await repo.GetByIdAsync(id);
    if (item is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    var response = new GetMenuItemByIdResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description, item.Ingredients);
    return TypedResults.Ok(response);
  }
}

using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static Ok<List<GetMenuItemsResponse>> Handle(
      IMenuItemRepository repo,
      ILogger<GetMenuItemsEndpoint> logger
      )
  {
    logger.LogInformation("Fetching all MenuItems");
    var items = repo.GetAll();
    var response = items.Select(MapToResponse).ToList();
    return TypedResults.Ok(response);
  }

  private static GetMenuItemsResponse MapToResponse(MenuItem item)
  {
    return new GetMenuItemsResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description);
  }
}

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
    var response = items.Select(i => new GetMenuItemsResponse(i.Id, i.Price.Value, i.Price.Currency, i.Name, i.ImgUrl)).ToList();
    return TypedResults.Ok(response);
  }
}

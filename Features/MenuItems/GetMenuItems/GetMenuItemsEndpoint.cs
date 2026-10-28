using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Stocks;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Ok<List<GetMenuItemsResponse>>> Handle(
      IMenuItemRepository repo,
      IStockRepository stockRepo,
      ILogger<GetMenuItemsEndpoint> logger,
      bool? onlyAvailable = null
      )
  {
    logger.LogInformation("Fetching all MenuItems");
    var items = await repo.GetAllAsync();
    if (onlyAvailable == true)
    {
      items = items.Where(item => item.Ingredients.All(i => stockRepo.GetStock(i) >= 1)).ToList();
    }
    var response = items.Select(MapToResponse).ToList();
    return TypedResults.Ok(response);
  }

  private static GetMenuItemsResponse MapToResponse(MenuItem item)
  {
    return new GetMenuItemsResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description, item.Ingredients);
  }
}

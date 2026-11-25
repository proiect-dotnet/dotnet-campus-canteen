using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.GetMenuItems;

public class GetMenuItemsHandler : IQueryHandler<GetMenuItemsQuery, IReadOnlyList<GetMenuItemsResponse>>
{
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<GetMenuItemsHandler> _logger;

  public GetMenuItemsHandler(IMenuItemRepository menuItemRepo, IStockRepository stockRepo, ILogger<GetMenuItemsHandler> logger)
  {
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
  }

  public async Task<Result<IReadOnlyList<GetMenuItemsResponse>>> HandleAsync(GetMenuItemsQuery query)
  {
    _logger.LogInformation("Fetching all MenuItems");
    var items = await _menuItemRepo.GetAllAsync();
    if (query.OnlyAvailable == true)
    {
      var stocks = await _stockRepo.GetAllStocksAsync();
      items = items.Where(item => item.IngredientCounts.All(pair => stocks.TryGetValue(pair.Key, out var q) && q >= pair.Value)).ToList();
    }

    if (query.ExcludeAllergens is { Count: > 0 })
    {
      var excluded = query.ExcludeAllergens.ToHashSet();
      items = items.Where(item => !item.GetAllergens().Any(excluded.Contains)).ToList();
    }

    IReadOnlyList<GetMenuItemsResponse> response = items.Select(MapToResponse).ToList();
    return Result.Success(response);
  }

  private static GetMenuItemsResponse MapToResponse(MenuItem item)
  {
    return new GetMenuItemsResponse(item.Id, item.Price.Value, item.Price.Currency, item.Name, item.ImgUrl, item.Description, item.Ingredients, item.IngredientCounts, item.GetAllergens());
  }
}
